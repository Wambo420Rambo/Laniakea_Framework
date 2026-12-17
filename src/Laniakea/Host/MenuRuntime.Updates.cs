using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using ImGuiNET;
using Laniakea.Builtin;
using Laniakea.Input;
using Laniakea.Model;
using Laniakea.Persistence;
using Laniakea.Rendering;
using Laniakea.Shell;

namespace Laniakea.Host;

// Once-a-frame updates: binds, hotkeys, config keys, the UI scale's fonts and edits (undo and reset: MenuRuntime.Undo.cs).
internal sealed partial class MenuRuntime
{
    private readonly HashSet<Row> _edited = [];
    private static bool CanResetRows(LaniakeaOptions options, SettingsFile file) =>
        file.CanReset && options.Has(MenuParts.ResetOnRightClick);

    // A new UI scale is baked into the fonts once it has stayed put this long (a slider drag passes through several).
    private const long FontRebuildMilliseconds = 300;
    private float _wantedScale = 1f;
    private (float Title, float Body, float Caption) _wantedSizes;
    private long _scaleChangedAt;

    // List items are built while their list draws, so their rows join the tracked menu on the next frame.
    private void SyncListRows()
    {
        _seenListRows.Clear();
        foreach (var source in _listSources) CollectListRows(source);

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

    private void CollectListRows(Lists.IListItemSource source)
    {
        var rows = source.ItemRows;
        for (var i = 0; i < rows.Count; i++)
            if (_seenListRows.Add(rows[i]) && rows[i].Control is Lists.IListItemSource nested)
                CollectListRows(nested);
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
        row.Hotkey?.Reserve(_options.MenuKey, _options.PanicKey);
        if (row.Control is BindControl) _bindRows.Add(row);
        if (row.Hotkey is not null && row.Member is not null) _hotkeyRows.Add(row);
    }

    // Binds are paused while the user types, chooses a picture or sets a key (and optionally while the menu is open).
    private void TickBinds()
    {
        CheckShortcuts();
        Context.BindsPaused = _pickerSuspendsKeys || _interaction.Typing || _interaction.Capturing || (!_options.BindsWhileMenuOpen && Menu.Visible);
        foreach (var row in _bindRows)
            if (row.Member!.Get() is Bind bind)
            {
                bind.Owner = Context;
                bind.Tick(SampleShortcut(bind.Key));
            }
    }

    private readonly HashSet<HotkeyAction> _firedHotkeys = [];
    private readonly record struct HotkeyAction(object Target, SettingsMember Member, Key Key)
    {
        public bool Equals(HotkeyAction other) =>
            ReferenceEquals(Target, other.Target) && ReferenceEquals(Member, other.Member) && Key == other.Key;

        public override int GetHashCode() => HashCode.Combine(RuntimeHelpers.GetHashCode(Target), RuntimeHelpers.GetHashCode(Member), Key);
    }

    // A row's hotkey flips its toggle or presses its button, like a click would (a row turned off by EnableIf ignores it).
    private void TickHotkeys()
    {
        foreach (var row in _hotkeyRows)
        {
            if (_shutdown) break;
            var hotkey = row.Hotkey!;
            if (!hotkey.Pressed(hotkey.Accepts(hotkey.Key) && SampleShortcut(hotkey.Key), Context.BindsPaused)) continue;
            var member = row.Member!;
            // Separate list positions keep their own edge and UI state, but
            // the same key activates one underlying setting or method once.
            if (member.TargetOrNull is not { } target || !row.Enabled ||
                !_firedHotkeys.Add(new(target, member.Declaration, hotkey.Key))) continue;

            if (row.Control is ButtonControl)
            {
                ButtonControl.Run(row.Label, member, Context, row.Store == Rows.MenuStore);
            }
            else if (member.Get() is bool on)
            {
                member.Set(!on);
                Notice($"{row.Label} {(on ? "off" : "on")}", on ? NoticeKind.Info : NoticeKind.Success);
            }

            MarkEdited(row);
            _file.MarkChanged(Environment.TickCount64);
        }
        _firedHotkeys.Clear();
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

    // A config's hotkey loads it, menu open or not (paused like binds while typing or setting a key).
    private void TickConfigKeys()
    {
        if (_pages?.Configs is not { } list || list.Hotkeys.Count == 0 || (Context.BindsPaused && !_pickerSuspendsKeys)) return;
        foreach (var (name, key) in list.Hotkeys)
        {
            var down = !_interaction.IsReserved(key) && SampleShortcut(key);
            if (down == list.KeysDown.GetValueOrDefault(name)) continue;
            list.KeysDown[name] = down;
            if (!down || Context.BindsPaused) continue;

            var blocked = false;
            var problem = list.Store.Load(name, () => blocked = true);
            if (problem is null)
            {
                list.Active = name;
                _file.MarkChanged(Environment.TickCount64);
            }

            var loaded = blocked ? $"Loaded config \"{name}\". Protected lists were kept." : $"Loaded config \"{name}\"";
            Notice(problem ?? loaded, problem is null ? NoticeKind.Success : NoticeKind.Error);
        }
    }

    // During picker suspension these levels only advance the edge trackers.
    private bool SampleShortcut(Key key) => (_keysLive || _pickerSuspendsKeys) && Context.FrameKeyDown(key);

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

}
