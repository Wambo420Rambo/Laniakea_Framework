using ImGuiNET;
using Laniakea.Builtin;
using Laniakea.Input;
using Laniakea.Model;
using Laniakea.Rendering;
using Laniakea.Shell;

namespace Laniakea.Host;

internal sealed partial class MenuRuntime
{
    /// <summary>
    /// One frame, inside the backend's ImGui frame. An error is kept in
    /// <see cref="Error"/> and the backend closed, instead of the process
    /// dying with no message (render loops often drop exceptions).
    /// </summary>
    public void Frame(bool keyboardPolicyCaptured = false)
    {
        if (_shutdown || Error is not null) return;
        Context.MakeCurrent();
        if (!keyboardPolicyCaptured) Context.CaptureKeyboardNavigation();
        try
        {
            _times.BeginFrame();
            RenderFrame();
            _times.EndFrame();
        }
        catch (Exception error)
        {
            Error ??= error;
            _backend.Close();
        }
    }

    internal event Action<string, bool>? SettingsProblem;

    private void RenderFrame()
    {
        // The panic key works at all times: menu hidden, unfocused, mid-capture.
        // The one exception: a panic key that is also a typing key (a letter,
        // a digit, Space; Delete and Backspace are refused by Validate) types
        // while a text box has the keyboard.
        Context.BeginKeyFrame();
        var panic = _panicKey.Pressed(Context.FrameKeyDown(_options.PanicKey));
        if (panic && !(_interaction.Typing && TextKeys.Contains(_options.PanicKey)))
        {
            _backend.Close();
            return;
        }

        // While a keybind is capturing or the search field is being typed in, the menu key is a key like any other.
        UpdateTarget();
        if (_shutdown) return;
        if (_menuKey.Pressed(Context.FrameKeyDown(_options.MenuKey)) && _keysLive && !_interaction.Capturing && !_interaction.Typing)
            Menu.Toggle();

        Mouse.Update();
        RunPosted();
        if (_shutdown) return;
        Guard(FrameStarted, "Frame handler");
        if (_shutdown) return;

        _file.Tick(Environment.TickCount64);
        if (SettingsProblem is { } report) _file.ReportProblems(report);
        if (_shutdown) return;
        SyncListRows();
        TickBinds();
        TickHotkeys();
        if (_shutdown) return;
        TickConfigKeys();
        if (_shutdown) return;

        if (!Fonts.Ready)
        {
            // An attached host can reject the startup request while its own
            // atlas rebuild is pending. Do not retry an already accepted one.
            if (!_initialFontsRequested) RequestInitialFonts();
            _changes.RefreshSnapshot();
            return;
        }

        _pages?.Apply(_skin);
        RebuildFonts();
        Tooltip.Apply(_skin.Theme);
        Textures.BeginFrame();

        var theme = _skin.Theme;
        Context.AnimationSpeed = theme.AnimationSpeed;
        _times.BeginDraw();
        DrawUser(new DrawContext(new Painter(ImGui.GetBackgroundDrawList()), theme, TargetArea()));
        _times.EndDraw();
        if (_shutdown) return;
        var open = Menu.Visible;
        _interaction.BeginFrame(); // panels, the menu and dialogs share one popup and one text focus
        try
        {
            if (_pages?.Watermark ?? _options.Watermark)
                _panels.DrawWatermark(open, _options.Title, (_pages?.WatermarkSize ?? 100) / 100f, _watermarkText, _pages?.FrameTimes == true ? _times : null);
            _panels.Draw(open, _drawingStopped);
            if (_shutdown) return;

            Menu.Draw();
            if (_shutdown) return;
            _panels.DrawNotices(open);
        }
        finally { _interaction.EndFrame(); }
        if (_shutdown) return;

        ReportEdits();
        UndoAndReset();
        _changes.RefreshSnapshot();

        if (Menu.Visible != _wasVisible)
        {
            _wasVisible = Menu.Visible;
            GuardVisibility(_wasVisible);
        }

        if (Menu.UnloadRequested)
            _backend.Close();
    }
}
