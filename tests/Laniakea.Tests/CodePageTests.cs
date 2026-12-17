using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>Pages made from code, immediate widgets and saved values.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class CodePageTests : IDisposable
{
    private sealed class Sample
    {
        [Toggle] public bool On;
    }

    private enum Mode
    {
        Fast,
        Slow,
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-code-{Guid.NewGuid():N}");

    public CodePageTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1280, 720);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private LaniakeaOptions Options() => new()
    {
        Title = "code-" + Guid.NewGuid().ToString("N"),
        ConfigsFolder = _folder,
        AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
    };

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    private static void Click(LaniakeaFrame frame, Vector2 at)
    {
        var io = ImGui.GetIO();
        io.AddMousePosEvent(at.X, at.Y);
        Frame(frame);
        io.AddMouseButtonEvent(0, true);
        Frame(frame);
        io.AddMouseButtonEvent(0, false);
        Frame(frame);
    }

    [Fact]
    public void A_code_page_is_listed_and_drawn_every_frame_with_every_widget()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options());
        var drawn = 0;
        bool on = true;
        float speed = 3f;
        int count = 2, pick = 1;
        var mode = Mode.Slow;
        var colour = new Vector4(1, 0, 0, 1);
        var key = Key.F;
        var name = "hello";
        string[] options = ["a", "b"];
        app.Pages.Add("Playground", ui =>
        {
            drawn++;
            ui.Text("Title", TextStyle.Title);
            ui.Toggle("On", ref on);
            ui.Slider("Speed", ref speed, 0f, 10f);
            ui.Slider("Count", ref count, 0, 5);
            ui.Dropdown("Pick", ref pick, options);
            ui.Dropdown("Mode", ref mode);
            ui.Color("Colour", ref colour);
            ui.Keybind("Key", ref key);
            ui.TextBox("Name", ref name);
            ui.Columns(left => left.Button("Left"), right => right.Button("Right"));
            ui.Card("Card", card => card.Toggle("Inside", ref on));
        }, Icon.Bolt, "Code");

        Assert.Contains("Playground", app.Pages.Names);
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        app.ShowPage("Playground");
        for (var i = 0; i < 3; i++) Frame(frame);
        app.Dispose();

        Assert.Equal(3, drawn);
        Assert.True(on);
        Assert.Equal(3f, speed);
        Assert.Equal((2, 1, Mode.Slow, Key.F, "hello"), (count, pick, mode, key, name));
    }

    [Fact]
    public void Removing_a_drawn_custom_page_releases_its_callback_while_the_menu_stays_open()
    {
        using var app = LaniakeaMenu.Create(new Sample(), Options());
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        var callbackTarget = DrawThenRemoveCustomPage(app, frame);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(callbackTarget.IsAlive);
        GC.KeepAlive(app);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference DrawThenRemoveCustomPage(LaniakeaApp<Sample> app, LaniakeaFrame frame)
    {
        var title = new object();
        app.Pages.Add("Temporary", ui => ui.Text(title.ToString()!));
        Frame(frame); // The render thread applies queued additions between frames.
        app.ShowPage("Temporary");
        Frame(frame);
        app.Pages.Remove("Temporary");
        Frame(frame);
        Assert.DoesNotContain("Temporary", app.Pages.Names);
        return new WeakReference(title);
    }

    [Fact]
    public void A_code_page_button_callback_runs_once_and_a_null_second_argument_is_an_id()
    {
        ImGui.GetIO().DisplaySize = new Vector2(1920, 1080);
        var app = LaniakeaMenu.Create(new Sample(), Options());
        var clicks = 0;
        app.Pages.Add("Buttons", ui =>
        {
            ui.Button("Run", () => clicks++);
            ui.Button("Null id", null); // must stay the (string text, string? id) overload
        }, Icon.Bolt, "Code");
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        app.ShowPage("Buttons");
        Frame(frame);

        Click(frame, new Vector2(810f, 344f));

        Assert.Equal(1, clicks);
        app.Dispose();
    }

    [Fact]
    public void A_toggle_and_a_slider_with_the_same_label_do_not_collide()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options());
        var on = false;
        var amount = 3f;
        Ui? seen = null;
        app.Panels.Add("Same", ui =>
        {
            seen = ui;
            ui.Toggle("Value", ref on);
            ui.Slider("Value", ref amount, 0f, 10f);
        }, new Vector2(40, 40), new Vector2(400, 200)).BringToFront();
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        Frame(frame);

        Assert.IsType<ToggleControl>(seen!.ControlOf("toggle", "Value"));
        Assert.IsType<FloatSliderControl>(seen.ControlOf("slider", "Value"));

        Click(frame, new Vector2(420f, 85f)); // the toggle's track
        Assert.True(on);
        Assert.Equal(3f, amount);

        Click(frame, new Vector2(300f, 119f)); // the slider's track
        Assert.True(on);
        Assert.True(amount < 3f);
        app.Dispose();
    }

    [Fact]
    public void Two_same_label_toggles_with_different_ids_stay_separate()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options());
        bool first = false, second = false;
        Ui? seen = null;
        app.Panels.Add("Ids", ui =>
        {
            seen = ui;
            ui.Toggle("Same", ref first, "one");
            ui.Toggle("Same", ref second, "two");
        }, new Vector2(40, 40), new Vector2(400, 200)).BringToFront();
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        Frame(frame);

        var a = seen!.ControlOf("toggle", "one");
        var b = seen.ControlOf("toggle", "two");
        Assert.NotNull(a);
        Assert.NotNull(b);
        Assert.NotSame(a, b);

        Click(frame, new Vector2(420f, 85f));  // the first row only
        Assert.True(first);
        Assert.False(second);
        Click(frame, new Vector2(420f, 119f)); // the second row only
        Assert.True(first);
        Assert.True(second);
        app.Dispose();
    }

    [Fact]
    public void Two_same_label_graphs_with_different_ids_keep_their_own_state()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options());
        var one = new History(8);
        var two = new History(8);
        Ui? seen = null;
        app.Panels.Add("Graphs", ui =>
        {
            seen = ui;
            ui.Graph("Frame rate", one, id: "one");
            ui.Graph("Frame rate", two, id: "two");
        }, new Vector2(40, 40), new Vector2(400, 260)).BringToFront();
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        Frame(frame);

        var a = seen!.StateOf("graph", "one");
        var b = seen.StateOf("graph", "two");
        Assert.NotNull(a);
        Assert.NotNull(b);
        Assert.NotSame(a, b);
        Assert.Same(a, seen.StateOf("graph", "one"));
        app.Dispose();
    }

    [Fact]
    public void Two_pages_with_one_name_are_refused()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options());
        app.Pages.Add("Extra", _ => { });
        Assert.Throws<ArgumentException>(() => app.Pages.Add("extra", _ => { }));
        app.Dispose();
    }

    [Fact]
    public void Two_quick_adds_of_one_page_name_are_refused_before_the_first_is_on_the_menu()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options());
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        app.Pages.Add("Playground", _ => { });
        Assert.Throws<ArgumentException>(() => app.Pages.Add("playground", _ => { }));
        Frame(frame);
        Assert.Contains("Playground", app.Pages.Names);
        app.Pages.Remove("Playground");
        Frame(frame);
        app.Pages.Add("Playground", _ => { }); // free again once removed
        app.Dispose();
    }

    [Fact]
    public void A_page_can_be_added_again_right_after_its_removal_is_queued()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options());
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        app.Pages.Add("Playground", _ => { });
        Frame(frame);
        app.Pages.Remove("Playground");
        app.Pages.Add("Playground", _ => { }); // used to throw while the removal was still queued
        Frame(frame);
        Assert.Single(app.Pages.Names, name => name == "Playground");
        Assert.Throws<ArgumentException>(() => app.Pages.Add("Playground", _ => { }));
        app.Dispose();
    }

    [Fact]
    public void Removing_the_open_page_while_running_goes_back_to_the_first_page()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options());
        var drawn = 0;
        app.Pages.Add("Extra", _ => drawn++);
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        app.ShowPage("Extra");
        Frame(frame);
        app.Pages.Remove("Extra");
        Frame(frame);
        Frame(frame);
        Assert.DoesNotContain("Extra", app.Pages.Names);
        Assert.Equal(1, drawn);

        app.Pages.Add("Late", _ => drawn++); // added while running: shows up next frame
        Frame(frame);
        app.ShowPage("Late");
        Frame(frame);
        Frame(frame);
        app.Dispose();
        Assert.Equal(2, drawn - 1);
    }

    [Fact]
    public void A_saved_value_round_trips_through_the_settings_file()
    {
        var options = Options();
        var app = LaniakeaMenu.Create(new Sample(), options);
        var volume = app.Saved("volume", 0.8f);
        var mode = app.Saved("mode", Mode.Fast);
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        volume.Value = 0.25f;
        mode.Value = Mode.Slow;
        Frame(frame);
        app.Dispose();

        var json = JsonNode.Parse(File.ReadAllText(options.SettingsFile!))!;
        Assert.Equal(0.25f, json["values"]!["volume"]!.GetValue<float>());

        var again = LaniakeaMenu.Create(new Sample(), options);
        var mode2 = again.Saved("mode", Mode.Fast);
        again.Attach(new FakeBackend()); // the file is read when the menu starts
        Assert.Equal(Mode.Slow, (Mode)mode2);
        Assert.Equal(0.25f, again.Saved("volume", 0.8f).Value);
        Assert.Throws<InvalidOperationException>(() => again.Saved("volume", 1));
        again.Dispose();
    }

    [Fact]
    public void A_bad_saved_value_keeps_its_default()
    {
        var options = Options();
        File.WriteAllText(options.SettingsFile!, """{"settings":{},"values":{"volume":"loud"}}""");
        var app = LaniakeaMenu.Create(new Sample(), options);
        app.Attach(new FakeBackend());
        Assert.Equal(0.8f, app.Saved("volume", 0.8f).Value);
        app.Dispose();
    }

    [Fact]
    public void A_code_page_allocates_nothing_a_frame()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options());
        var volume = app.Saved("volume", 0.5f);
        bool on = false;
        float speed = 2f;
        var mode = Mode.Fast;
        app.Pages.Add("Playground", ui =>
        {
            ui.Text("Hello");
            ui.Toggle("On", ref on);
            ui.Slider("Speed", ref speed, 0f, 10f);
            ui.Slider("Volume", volume, 0f, 1f);
            ui.Dropdown("Mode", ref mode);
            ui.Button("Go");
        });
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        app.ShowPage("Playground");
        for (var i = 0; i < 300; i++) Frame(frame);
        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 60; i++) Frame(frame);
        var bytes = (GC.GetAllocatedBytesForCurrentThread() - start) / 60;
        app.Dispose();
        Assert.Equal(0, bytes);
    }

    [Fact]
    public void Widgets_pick_up_a_new_range_or_text_limit_on_the_next_call()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options());
        float speed = 5f, max = 10f;
        int count = 3, top = 5;
        var name = "abc";
        var limit = 64;
        Ui? seen = null;
        app.Pages.Add("Live", ui =>
        {
            seen = ui;
            ui.Slider("Speed", ref speed, 0f, max);
            ui.Slider("Count", ref count, 0, top);
            ui.Number("Amount", ref speed, 0f, max);
            ui.TextBox("Name", ref name, maxLength: limit);
        }, Icon.Bolt, "Code");
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        app.ShowPage("Live");
        Frame(frame);
        var kinds = new[] { "slider", "islider", "number", "text" };
        var names = new[] { "Speed", "Count", "Amount", "Name" };
        var first = kinds.Select((kind, i) => seen!.ControlOf(kind, names[i])).ToArray();
        Frame(frame);
        Assert.Equal(first, kinds.Select((kind, i) => seen!.ControlOf(kind, names[i])));

        (max, top, limit) = (2f, 1, 8);
        Frame(frame);
        app.Dispose();
        var slider = Assert.IsType<FloatSliderControl>(seen!.ControlOf("slider", "Speed"));
        var whole = Assert.IsType<IntSliderControl>(seen.ControlOf("islider", "Count"));
        for (var i = 0; i < first.Length; i++) Assert.NotSame(first[i], seen.ControlOf(kinds[i], names[i]));
        var v = 5f;
        slider.Sanitize(ref v);
        var n = 3;
        whole.Sanitize(ref n);
        Assert.Equal((2f, 1), (v, n));
    }
}
