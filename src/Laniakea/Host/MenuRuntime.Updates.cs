using System.Collections.Concurrent;
using ImGuiNET;
using Laniakea.Builtin;
using Laniakea.Input;
using Laniakea.Model;
using Laniakea.Persistence;
using Laniakea.Rendering;
using Laniakea.Shell;

namespace Laniakea.Host;

// Once-a-frame updates: binds, hotkeys, config keys, the UI scale's fonts, edits, undo and reset.
internal sealed partial class MenuRuntime
{
    // A new UI scale is baked into the fonts once it has stayed put this long (a slider drag passes through several).
    private const long FontRebuildMilliseconds = 300;
    private float _wantedScale = 1f;
    private (float Title, float Body, float Caption) _wantedSizes;
    private long _scaleChangedAt;

    // List items are built while their list draws, so their rows join the tracked menu on the next frame.
    private void SyncListRows()
    {
        _seenListRows.Clear();
        foreach (var source in _listSources)
            for (var i = 0; i < source.ItemRows.Count; i++)
                _seenListRows.Add(source.ItemRows[i]);

        var changed = _seenListRows.Count != _listRows.Count;
        if (!changed)
            foreach (var row in _seenListRows)
                if (!_listRows.Contains(row)) { changed = true; break; }
        if (!changed) return;

        foreach (var row in _listRows)
            if (!_seenListRows.Contains(row)) _changes.Untrack(row);
        foreach (var row in _seenListRows)
            if (!_listRows.Contains(row)) _changes.Track(row);
        _listRows.Clear();
        foreach (var row in _seenListRows) _listRows.Add(row);
        RebuildTickRows();
    }

    // The static rows, then the current list items' rows: binds and hotkeys work inside lists too.
    private void RebuildTickRows()
    {
        _bindRows.Clear();
        _hotkeyRows.Clear();
        foreach (var row in _model.AllRows) AddTickRow(row);
        foreach (var row in _listRows) AddTickRow(row);
    }

    private void AddTickRow(Row row)
    {
        if (row.Control is BindControl) _bindRows.Add(row);
        if (row.Hotkey is not null && row.Member is not null) _hotkeyRows.Add(row);
    }

    // Binds are paused while the user types or sets a key (and, if the app asks, while the menu is open); toggles count presses.
    private void TickBinds()
    {
        Context.BindsPaused = _interaction.Typing || _interaction.Capturing || (!_options.BindsWhileMenuOpen && Menu.Visible);
        foreach (var row in _bindRows)
            if (row.Member!.Get() is Bind bind)
            {
                bind.Owner = Context;
                bind.Tick(_keysLive && Context.IsKeyDown(bind.Key));
            }
    }

    // A row's hotkey flips its toggle or presses its button, like a click would (a row turned off by EnableIf ignores it).
    private void TickHotkeys()
    {
        foreach (var row in _hotkeyRows)
        {
            var hotkey = row.Hotkey!;
            if (!hotkey.Pressed(_keysLive && Keyboard.IsDown(hotkey.Key), Context.BindsPaused) || !row.Enabled) continue;

            if (row.Control is ButtonControl)
            {
                ButtonControl.Run(row.Label, row.Member);
            }
            else if (row.Member!.Get() is bool on)
            {
                row.Member.Set(!on);
                Notice($"{row.Label} {(on ? "off" : "on")}", on ? NoticeKind.Info : NoticeKind.Success);
            }

            MarkEdited(row);
            _file.MarkChanged(Environment.TickCount64);
        }
    }

    // A saved row is checked alone. A button, label or separator has no saved value:
    // its method may have changed any setting, so the whole menu is checked.
    private void MarkEdited(Row? row)
    {
        if (row is { Saved: true }) _edited.Add(row);
        else _editedUnknown = true;
    }

    /// <summary>Asks the backend for the fonts again (after it lost its textures, for example a GPU reset).</summary>
    public void ReloadFonts() => Fonts.Load(_backend, _skin.Theme, Fonts.Requested);

    // A new UI scale or a theme with other font sizes is baked once it has stayed put for a moment.
    private void RebuildFonts()
    {
        var now = Environment.TickCount64;
        var theme = _skin.Theme;
        var sizes = (theme.TitleFontSize, theme.BodyFontSize, theme.CaptionFontSize);
        if (MathF.Abs(Menu.Scale - _wantedScale) > 0.001f || sizes != _wantedSizes)
        {
            _wantedScale = Menu.Scale;
            _wantedSizes = sizes;
            _scaleChangedAt = now;
        }

        if ((MathF.Abs(_wantedScale - Fonts.Requested) > 0.001f || sizes != Fonts.RequestedSizes)
            && now - _scaleChangedAt >= FontRebuildMilliseconds)
            Fonts.Load(_backend, theme, _wantedScale);
    }

    // A right-clicked row goes back to its default; Ctrl+Z (menu open, not typing) undoes the last change.
    // Either can be turned off in LaniakeaOptions.MenuParts.
    private void UndoAndReset()
    {
        if (_interaction.ResetRequested is { } row)
        {
            _interaction.ResetRequested = null;
            if (_options.Has(MenuParts.ResetOnRightClick) && _changes.ResetRow(row))
            {
                _file.MarkChanged(Environment.TickCount64);
                Notice(_options.Has(MenuParts.Undo)
                    ? $"{row.Label} is back to its default (Ctrl+Z to undo)"
                    : $"{row.Label} is back to its default", NoticeKind.Info);
            }
        }

        if (!_options.Has(MenuParts.Undo) || !Menu.Visible || _interaction.Typing || _interaction.Capturing) return;
        var io = ImGui.GetIO();
        if (!io.KeyCtrl || !ImGui.IsKeyPressed(ImGuiKey.Z, false)) return;
        if (_changes.Undo() is not { } undone)
        {
            Notice("Nothing to undo", NoticeKind.Info);
            return;
        }

        _file.MarkChanged(Environment.TickCount64);
        Notice(undone.Length == 1 ? $"Undid {undone[0].Label}" : $"Undid {undone.Length} changes", NoticeKind.Info);
    }

    // A config's hotkey loads it, menu open or not (paused like binds while typing or setting a key).
    private void TickConfigKeys()
    {
        if (_pages?.Configs is not { } list || list.Hotkeys.Count == 0 || Context.BindsPaused) return;
        foreach (var (name, key) in list.Hotkeys)
        {
            var down = _keysLive && Keyboard.IsDown(key);
            if (down == list.KeysDown.GetValueOrDefault(name)) continue;
            list.KeysDown[name] = down;
            if (!down) continue;

            var problem = list.Store.Load(name);
            if (problem is null)
            {
                list.Active = name;
                _file.MarkChanged(Environment.TickCount64);
            }

            Notice(problem ?? $"Loaded config \"{name}\"", problem is null ? NoticeKind.Success : NoticeKind.Error);
        }
    }

    // Every user edit of this frame, reported once the frame is drawn: only the rows that were edited are looked at.
    private void ReportEdits()
    {
        if (_file.Values.TakeChanged()) _file.MarkChanged(Environment.TickCount64);
        if (_editedUnknown)
            _changes.CheckAndSettle(ChangeReason.User); // a callback may have touched anything: full check
        else if (_editedValues)
            // A Ui value widget changed: check the value slots (and any objects edited through their own row), not every object's JSON.
            _changes.CheckAndSettle(ChangeReason.User, _edited.Count > 0 ? _edited : null, valuesOnly: true);
        else if (_edited.Count > 0)
            _changes.CheckAndSettle(ChangeReason.User, _edited);
        _editedUnknown = false;
        _editedValues = false;
        _edited.Clear();
    }

    // ImGui would write imgui.ini next to the exe; Laniakea UI keeps no ImGui window state.
    private static unsafe void DisableIniFile() => ImGuiNET.ImGui.GetIO().NativePtr->IniFilename = null;
}
