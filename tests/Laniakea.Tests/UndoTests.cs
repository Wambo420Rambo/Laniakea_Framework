using System.Numerics;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>
/// Ctrl+Z and Ctrl+Y on real frames: what they report, when they are ignored,
/// that undoing is not itself recorded, and when redo is given up. The
/// history's own rules (merging a drag, the 32-entry cap) are in
/// Win32WrapperTests and ShareCodeTests.
/// </summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class UndoTests : IDisposable
{
    public sealed class Sample
    {
        [Toggle] public bool On;
        [Slider(0, 180)] public float Fov = 90;
    }

    private readonly IntPtr _context;

    public UndoTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1280, 720);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
    }

    public void Dispose() => ImGui.DestroyContext(_context);

    private static LaniakeaApp<Sample> NewApp(out LaniakeaFrame frame)
    {
        var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = "undo-" + Guid.NewGuid().ToString("N"),
            AutoSave = false,
            ErrorDialog = ErrorDialog.Never,
        });
        frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        return app;
    }

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    private static void CtrlZ(LaniakeaFrame frame)
    {
        var io = ImGui.GetIO();
        io.AddKeyEvent(ImGuiKey.ModCtrl, true);
        io.AddKeyEvent(ImGuiKey.Z, true);
        Frame(frame);
        io.AddKeyEvent(ImGuiKey.Z, false);
        io.AddKeyEvent(ImGuiKey.ModCtrl, false);
        Frame(frame);
    }

    private static void Press(LaniakeaFrame frame, ImGuiKey key, bool shift = false)
    {
        var io = ImGui.GetIO();
        io.AddKeyEvent(ImGuiKey.ModCtrl, true);
        if (shift) io.AddKeyEvent(ImGuiKey.ModShift, true);
        io.AddKeyEvent(key, true);
        Frame(frame);
        io.AddKeyEvent(key, false);
        if (shift) io.AddKeyEvent(ImGuiKey.ModShift, false);
        io.AddKeyEvent(ImGuiKey.ModCtrl, false);
        Frame(frame);
    }

    private static void CtrlY(LaniakeaFrame frame) => Press(frame, ImGuiKey.Y);

    private static void UserEdit(LaniakeaApp<Sample> app, Action<Sample> edit)
    {
        edit(app.Settings);
        app.Setup.Changes.CheckAndSettle(ChangeReason.User);
    }

    [Fact]
    public void Ctrl_Z_reports_an_undo_and_the_undo_itself_is_not_recorded()
    {
        using var app = NewApp(out var frame);
        UserEdit(app, s => s.Fov = 120);
        Thread.Sleep(1100); // past the merge window: the next edit is its own step
        UserEdit(app, s => s.On = true);
        Assert.Equal(2, app.Setup.Changes.History.Count);

        var changes = new List<SettingChange>();
        app.Changed += changes.Add;
        CtrlZ(frame);

        Assert.False(app.Settings.On);
        Assert.Equal(120f, app.Settings.Fov); // only the newest step went back
        var change = Assert.Single(changes);
        Assert.Equal(("On", ChangeReason.Undo), (change.Name, change.Reason));
        Assert.Equal(1, app.Setup.Changes.History.Count); // the undo didn't add a step of its own

        CtrlZ(frame);
        Assert.Equal(90f, app.Settings.Fov);
        CtrlZ(frame); // nothing left: nothing changes and nothing throws
        Assert.Equal(90f, app.Settings.Fov);
        Assert.Null(app.Error);
    }

    [Fact]
    public void Ctrl_Z_does_nothing_while_the_menu_is_hidden()
    {
        using var app = NewApp(out var frame);
        UserEdit(app, s => s.Fov = 120);
        app.Visible = false;
        Frame(frame);

        CtrlZ(frame);
        Assert.Equal(120f, app.Settings.Fov);
        Assert.Equal(1, app.Setup.Changes.History.Count);

        app.Visible = true;
        Frame(frame);
        CtrlZ(frame);
        Assert.Equal(90f, app.Settings.Fov);
    }

    [Fact]
    public void A_change_from_code_is_not_undone_by_Ctrl_Z()
    {
        using var app = NewApp(out var frame);
        UserEdit(app, s => s.Fov = 120);
        app.Set(s => s.On, true); // the developer's code, not the user
        Frame(frame);

        CtrlZ(frame);
        Assert.True(app.Settings.On);
        Assert.Equal(90f, app.Settings.Fov);
    }

    [Fact]
    public void Ctrl_Y_brings_back_what_Ctrl_Z_took_back_step_by_step()
    {
        using var app = NewApp(out var frame);
        UserEdit(app, s => s.Fov = 120);
        Thread.Sleep(1100);
        UserEdit(app, s => s.On = true);

        CtrlZ(frame);
        CtrlZ(frame);
        Assert.Equal((90f, false), (app.Settings.Fov, app.Settings.On));
        Assert.Equal(2, app.Setup.Changes.History.RedoCount);

        var changes = new List<SettingChange>();
        app.Changed += changes.Add;
        CtrlY(frame); // the last undone step comes back first: Fov
        Assert.Equal((120f, false), (app.Settings.Fov, app.Settings.On));
        var change = Assert.Single(changes);
        Assert.Equal(("Fov", ChangeReason.Redo), (change.Name, change.Reason));

        Press(frame, ImGuiKey.Z, shift: true); // Ctrl+Shift+Z is redo too, not undo
        Assert.Equal((120f, true), (app.Settings.Fov, app.Settings.On));
        Assert.Equal(0, app.Setup.Changes.History.RedoCount);

        CtrlY(frame); // nothing left to redo: nothing changes
        Assert.Equal((120f, true), (app.Settings.Fov, app.Settings.On));

        CtrlZ(frame); // a redone step can be undone again
        Assert.False(app.Settings.On);
        Assert.Equal(120f, app.Settings.Fov);
        Assert.Null(app.Error);
    }

    [Fact]
    public void A_new_edit_gives_up_the_redo_but_a_change_from_code_does_not()
    {
        using var app = NewApp(out var frame);
        UserEdit(app, s => s.Fov = 120);
        CtrlZ(frame);
        Assert.Equal(1, app.Setup.Changes.History.RedoCount);

        app.Set(s => s.On, true); // the developer's code (or a game loop setting a value every frame): redo stays
        Frame(frame);
        Assert.Equal(1, app.Setup.Changes.History.RedoCount);

        UserEdit(app, s => s.Fov = 100); // the user's own new edit: the undone 120 can't come back on top of it
        Assert.Equal(0, app.Setup.Changes.History.RedoCount);
        CtrlY(frame);
        Assert.Equal(100f, app.Settings.Fov);
    }

    [Fact]
    public void Loading_a_config_that_changes_values_gives_up_the_redo()
    {
        using var app = NewApp(out var frame);
        var config = ConfigWith(app, 77);
        UserEdit(app, s => s.Fov = 120);
        CtrlZ(frame);
        Assert.Equal(1, app.Setup.Changes.History.RedoCount);

        Assert.True(app.Config.FromCode(config).Applied); // applied between frames
        Frame(frame);
        Assert.Equal(77f, app.Settings.Fov);
        Assert.Equal(0, app.Setup.Changes.History.RedoCount);

        CtrlY(frame);
        Assert.Equal(77f, app.Settings.Fov);
    }

    // A config code of this app with Fov set to <paramref name="fov"/>; the running settings are left as they were.
    private static string ConfigWith(LaniakeaApp<Sample> app, float fov)
    {
        var keep = app.Settings.Fov;
        app.Settings.Fov = fov;
        var code = app.Config.ToCode();
        app.Settings.Fov = keep;
        return code;
    }
}
