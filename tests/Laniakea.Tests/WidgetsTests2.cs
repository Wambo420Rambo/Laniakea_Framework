using System.Numerics;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>Table, graph, tree, right-click menu, dialogs and buttons on one line.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class WidgetsTests2 : IDisposable
{
    private sealed class Sample
    {
        [Toggle] public bool On;
    }

    private sealed record Row(string Name, int Score)
    {
        public string ScoreText { get; } = Score.ToString();
    }

    private const float Left = 50f, Top = 72f;
    private static readonly string[] Actions = ["Copy", "Delete"];

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-widgets2-{Guid.NewGuid():N}");

    public WidgetsTests2()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1920, 1080);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private LaniakeaApp<Sample> App(Sample? settings = null) => LaniakeaMenu.Create(settings ?? new Sample(), new LaniakeaOptions
    {
        Title = "widgets2-" + Guid.NewGuid().ToString("N"),
        ConfigsFolder = _folder,
        AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
    });

    private static LaniakeaFrame Start(LaniakeaApp<Sample> app, Action<Ui> draw)
    {
        app.Panels.Add("Test", draw, new Vector2(40, 40), new Vector2(400, 420)).BringToFront();
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        Frame(frame);
        return frame;
    }

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    private static void Click(LaniakeaFrame frame, Vector2 at, int button = 0)
    {
        var io = ImGui.GetIO();
        io.AddMousePosEvent(at.X, at.Y);
        Frame(frame);
        io.AddMouseButtonEvent(button, true);
        Frame(frame);
        io.AddMouseButtonEvent(button, false);
        Frame(frame);
    }

    private static readonly Row[] Rows = [new("Cleo", 15), new("Alice", 21), new("Bob", 9), new("Dan", 30), new("Eve", 2)];

    private static readonly TableColumn<Row>[] Columns =
    [
        new("Name", r => r.Name),
        new("Score", r => r.ScoreText) { Width = 100, SortBy = r => r.Score, AlignRight = true },
    ];

    [Fact]
    public void Table_sorts_by_a_clicked_title_selects_rows_and_scrolls()
    {
        var app = App();
        var selected = -1;
        var frame = Start(app, ui => ui.Table("t", Rows, Columns, ref selected, visibleRows: 3));
        // Header 26 tall, rows 24. Unsorted: Cleo, Alice, Bob.
        Click(frame, new Vector2(Left + 50f, Top + 26f + 24f + 12f));
        Assert.Equal(1, selected); // Alice

        Click(frame, new Vector2(Left + 50f, Top + 13f)); // sort by name
        Click(frame, new Vector2(Left + 50f, Top + 26f + 12f));
        Assert.Equal(1, selected); // Alice is first now

        Click(frame, new Vector2(Left + 330f, Top + 13f)); // by score, low first
        Click(frame, new Vector2(Left + 330f, Top + 13f)); // high first
        Click(frame, new Vector2(Left + 50f, Top + 26f + 12f));
        Assert.Equal(3, selected); // Dan, 30

        var io = ImGui.GetIO();
        io.AddMouseWheelEvent(0f, -5f); // scroll to the end: Bob and Eve show last
        Frame(frame);
        Click(frame, new Vector2(Left + 50f, Top + 26f + 2 * 24f + 12f));
        Assert.Equal(4, selected); // Eve, 2
        app.Dispose();
    }

    [Fact]
    public void History_keeps_the_newest_values_in_order()
    {
        var history = new History(3);
        Assert.Equal(0f, history.Latest);
        foreach (var v in new[] { 1f, 2f, 3f, 4f }) history.Add(v);
        Assert.Equal(3, history.Count);
        Assert.Equal([2f, 3f, 4f], new[] { history[0], history[1], history[2] });
        Assert.Equal(4f, history.Latest);
        Span<float> two = stackalloc float[2];
        Assert.Equal(2, history.CopyTo(two));
        Assert.Equal(3f, two[0]);
        Assert.Equal(4f, two[1]);
        history.Clear();
        Assert.Equal(0, history.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => history[0]);
    }

    [Fact]
    public void Tree_nodes_open_on_click_and_indent_their_children()
    {
        var app = App();
        var childX = 0f;
        var open = false;
        var frame = Start(app, ui =>
        {
            open = ui.Tree("Teams");
            if (!open) return;
            childX = ui.Cursor.X;
            ui.Text("Red");
            ui.TreeEnd();
        });
        Assert.False(open);
        Click(frame, new Vector2(Left + 40f, Top + 10f));
        Assert.True(open);
        Assert.Equal(Left + new Theme().ListIndent, childX);
        Click(frame, new Vector2(Left + 40f, Top + 10f));
        Assert.False(open);
        app.Dispose();
    }

    [Fact]
    public void Right_click_opens_a_menu_and_returns_the_pick_once()
    {
        var app = App();
        var picks = new List<int>();
        var frame = Start(app, ui =>
        {
            ui.Button("Target");
            var picked = ui.ContextMenu("menu", Actions);
            if (picked >= 0) picks.Add(picked);
        });
        Click(frame, new Vector2(Left + 20f, Top + 14f), button: 1);
        // The menu opens at the mouse; items are 26 tall after a 4 px edge.
        Click(frame, new Vector2(Left + 40f, Top + 14f + 4f + 26f + 13f));
        Frame(frame);
        Assert.Equal([1], picks);
        app.Dispose();
    }

    [Fact]
    public void Confirm_dims_the_screen_runs_on_yes_and_closes_on_cancel_or_esc()
    {
        var app = App();
        var yes = 0;
        var pressed = 0;
        var frame = Start(app, ui => { if (ui.Button("Press")) pressed++; });
        app.Confirm("Delete?", "", () => yes++);
        Frame(frame);
        Click(frame, new Vector2(Left + 20f, Top + 14f)); // under the dim: nothing
        Assert.Equal(0, pressed);

        // Dialog 400 wide, centred; buttons on its first line under the title (46) and a 6 px spacer.
        var height = 46f + 6f + 28f + 16f;
        var box = new Vector2((1920f - 400f) / 2f, (1080f - height) / 2f);
        Click(frame, box + new Vector2(18f + 20f, 46f + 6f + 14f));
        Assert.Equal(1, yes);
        Click(frame, new Vector2(Left + 20f, Top + 14f));
        Assert.Equal(1, pressed); // gone: clicks reach the panel again

        app.Confirm("Again?", "", () => yes++);
        Frame(frame);
        ImGui.GetIO().AddKeyEvent(ImGuiKey.Escape, true);
        Frame(frame);
        ImGui.GetIO().AddKeyEvent(ImGuiKey.Escape, false);
        Frame(frame);
        Click(frame, new Vector2(Left + 20f, Top + 14f));
        Assert.Equal(2, pressed);
        Assert.Equal(1, yes);
        app.Dispose();
    }

    [Fact]
    public void Buttons_fit_their_text_so_several_share_a_line()
    {
        var app = App();
        int a = 0, b = 0;
        var frame = Start(app, ui =>
        {
            if (ui.Button("One")) a++;
            ui.Same();
            if (ui.Button("Two")) b++;
        });
        Click(frame, new Vector2(Left + 20f, Top + 14f));
        Click(frame, new Vector2(Left + 80f + 8f + 20f, Top + 14f));
        Assert.Equal((1, 1), (a, b));
        app.Dispose();
    }

    [Fact]
    public void The_new_widgets_allocate_nothing_a_frame()
    {
        var app = App();
        var number = 5;
        var text = "notes";
        var date = new DateOnly(2026, 12, 6);
        var time = new TimeOnly(9, 0);
        var selected = 0;
        var history = new History(60);
        var frame = Start(app, ui =>
        {
            history.Add(selected);
            ui.Number("N", ref number, 0, 10);
            ui.TextArea("T", ref text, 2);
            ui.Date("D", ref date);
            ui.Time("H", ref time);
            ui.Table("t", Rows, Columns, ref selected, 3);
            ui.ContextMenu("m", Actions);
            if (ui.Tree("Tree", openAtFirst: true)) { ui.Text("x"); ui.TreeEnd(); }
            ui.Graph("G", history, suffix: " fps");
        });
        for (var i = 0; i < 300; i++) Frame(frame);
        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 60; i++) Frame(frame);
        var bytes = (GC.GetAllocatedBytesForCurrentThread() - start) / 60;
        app.Dispose();
        Assert.Equal(0, bytes);
    }
}
