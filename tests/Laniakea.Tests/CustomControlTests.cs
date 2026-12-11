using System.Numerics;
using System.Runtime.CompilerServices;
using ImGuiNET;
using Laniakea.Builtin;
using Laniakea.Input;
using Laniakea.Persistence;
using Laniakea.Rendering;

namespace Laniakea.Tests;

// The public custom-control surface, including a real composite control.
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class CustomControlTests : IDisposable
{
    public sealed class SplitAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
        : ControlAttribute<SplitControl>(line, file);

    /// <summary>A composite control: two child contexts in one row, each with its own id.</summary>
    public sealed class SplitControl : Control<int>
    {
        public static string? LeftId;
        public static string? RightId;

        public override void Draw(ControlContext context, ref int value)
        {
            var bounds = context.Bounds;
            var half = bounds.W * 0.5f;
            var left = context.Child(new Rect(bounds.X, bounds.Y, half, bounds.H), ".left");
            var right = context.Child(new Rect(bounds.X + half, bounds.Y, half, bounds.H), ".right");
            (LeftId, RightId) = (left.Id, right.Id);

            if (left.Clicked(left.Bounds, out var leftHovered)) value = 1;
            if (right.Clicked(right.Bounds, out var rightHovered)) value = 2;

            var theme = context.Theme;
            if (leftHovered) context.Painter.Fill(left.Bounds, theme.Hover, theme.FrameRadius);
            if (rightHovered) context.Painter.Fill(right.Bounds, theme.Hover, theme.FrameRadius);
            context.Painter.Text(TextStyle.Caption, left.Bounds, "L", theme.Ink, Align.Center);
            context.Painter.Text(TextStyle.Caption, right.Bounds, "R", theme.Ink, Align.Center);
        }
    }

    public sealed class EphemeralAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
        : ControlAttribute<EphemeralControl>(line, file);

    /// <summary>Not written to the settings file or configs.</summary>
    public sealed class EphemeralControl : Control<int>
    {
        public override bool Saved => false;
        public override void Draw(ControlContext context, ref int value) { }
    }

    public sealed class ReadOnlyAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
        : ControlAttribute<ReadOnlyControl>(line, file);

    /// <summary>Only reads its member: a get-only property is fine.</summary>
    public sealed class ReadOnlyControl : Control<int>
    {
        public override bool ReadOnly => true;
        public override bool Saved => false;
        public override void Draw(ControlContext context, ref int value) { }
    }

    public sealed class HiddenSavedAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
        : ControlAttribute<HiddenSavedControl>(line, file);

    /// <summary>Saved but never shown on a page.</summary>
    public sealed class HiddenSavedControl : Control<int>
    {
        public override bool Hidden => true;
        public override void Draw(ControlContext context, ref int value) { }
    }

    public sealed class Sample
    {
        [Toggle] public bool On = true;
        [Split] public int Side;
        [Ephemeral] public int Temporary = 3;
        [ReadOnly] public int Read => 7;
        [HiddenSaved] public int Secret = 5;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-custom-{Guid.NewGuid():N}");

    public CustomControlTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1920, 1080);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Fonts.UseBuiltIn();
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static void Frame(Action draw)
    {
        ImGui.NewFrame();
        ImGui.SetNextWindowPos(Vector2.Zero);
        ImGui.SetNextWindowSize(new Vector2(600, 200));
        ImGui.Begin("custom", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove);
        draw();
        ImGui.End();
        ImGui.Render();
    }

    // F11: a control works on its own app's state even when another context is current.
    [Fact]
    public void A_control_uses_its_own_apps_context_not_the_current_one()
    {
        var mine = new Laniakea.Host.LaniakeaContext();
        var other = Laniakea.Host.LaniakeaContext.Current;
        var interaction = new Interaction(Key.Insert, Key.Delete, mine);
        other.MakeCurrent();
        string? pressed = null;
        mine.ButtonPressed = press => pressed = press.Name;

        var context = new ControlContext(default, new Theme(), new Rect(0f, 0f, 10f, 10f), "##own", interaction, new Rect(0f, 0f, 10f, 10f));
        Assert.Same(mine, context.App);
        Assert.NotSame(other, context.App);
        ButtonControl.Run("Go", null, context.App);
        Assert.Equal("Go", pressed);
    }

    [Fact]
    public void A_composite_control_gets_child_contexts_and_only_the_clicked_child_changes()
    {
        var interaction = new Interaction(Key.Insert, Key.Delete);
        var theme = new Theme();
        var control = new SplitControl();
        var area = new Rect(10f, 10f, 300f, 26f);
        var value = 0;
        void Draw()
        {
            var context = new ControlContext(new Painter(ImGui.GetWindowDrawList()), theme, area, "##custom.split",
                interaction, new Rect(0f, 0f, 600f, 200f));
            control.Draw(context, ref value);
        }

        Frame(Draw);
        Assert.NotEqual(SplitControl.LeftId, SplitControl.RightId);
        Assert.EndsWith(".left", SplitControl.LeftId);
        Assert.EndsWith(".right", SplitControl.RightId);

        var io = ImGui.GetIO();
        io.AddMousePosEvent(area.X + 40f, area.Center.Y);
        Frame(Draw);
        io.AddMouseButtonEvent(0, true);
        Frame(Draw);
        io.AddMouseButtonEvent(0, false);
        Frame(Draw);
        Assert.Equal(1, value);

        io.AddMousePosEvent(area.X + 240f, area.Center.Y);
        Frame(Draw);
        io.AddMouseButtonEvent(0, true);
        Frame(Draw);
        io.AddMouseButtonEvent(0, false);
        Frame(Draw);
        Assert.Equal(2, value);
    }

    [Fact]
    public void Capability_flags_build_read_only_unsaved_and_hidden_rows()
    {
        var setup = MenuSetup.Build(new Sample(), new LaniakeaOptions { ConfigsPage = false, ThemePage = false });
        var rows = setup.Model.AllRows.ToList();
        var shown = setup.Model.Pages.SelectMany(page => page.Sections).SelectMany(section => section.AllRows).ToList();

        var split = rows.Single(row => row.Member?.Name == "Side");
        Assert.IsType<SplitControl>(split.Control);
        Assert.True(split.Saved);
        Assert.Contains(split, shown);

        var temporary = rows.Single(row => row.Member?.Name == "Temporary");
        Assert.False(temporary.Saved);
        Assert.Contains(temporary, shown); // an unsaved action/view still shows

        var read = rows.Single(row => row.Member?.Name == "Read");
        Assert.True(read.Control.ReadOnly);
        Assert.False(read.Saved);

        var secret = rows.Single(row => row.Member?.Name == "Secret");
        Assert.True(secret.Control.Hidden);
        Assert.True(secret.Saved);
        Assert.DoesNotContain(secret, shown);

        var path = Path.Combine(_folder, "s.json");
        new SettingsFile(setup.Model, path, null).Save();
        var json = File.ReadAllText(path);
        Assert.Contains("\"Secret\": 5", json);
        Assert.DoesNotContain("Temporary", json);
    }
}
