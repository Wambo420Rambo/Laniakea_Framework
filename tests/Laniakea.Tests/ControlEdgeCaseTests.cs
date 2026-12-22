using System.Collections.Concurrent;
using System.Numerics;
using ImGuiNET;
using Laniakea.Input;
using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea.Tests;

// Controls drawn on their own, without a menu.
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class ControlEdgeCaseTests : IDisposable
{
    private readonly Host.LaniakeaContext _app = new();
    private readonly IntPtr _context = ImGui.CreateContext();
    private readonly Interaction _input;
    private static ImGuiIOPtr Io => ImGui.GetIO();

    public ControlEdgeCaseTests()
    {
        _app.KeyboardNavigationRequested = true;
        _app.CaptureKeyboardNavigation();
        _app.MakeCurrent();
        _input = new Interaction(Key.Insert, Key.End, _app);
        ImGui.SetCurrentContext(_context);
        var io = Io;
        io.ConfigFlags |= ImGuiConfigFlags.NavEnableKeyboard | ImGuiConfigFlags.NavEnableGamepad;
        io.DisplaySize = new Vector2(1280, 720);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
        io.Fonts.AddFontDefault();
        io.Fonts.Build();
        Fonts.UseBuiltIn();
    }

    public void Dispose()
    {
        _app.Translate = null;
        _app.ReleaseCurrent();
        ImGui.DestroyContext(_context);
    }

    [Theory]
    [InlineData(4f / 3f)]
    [InlineData(1.5f)]
    [InlineData(2f / 3f)]
    public unsafe void Scaled_fields_restore_input_and_dividers_have_whole_pixel_edges(float scale)
    {
        Io.MousePos = new Vector2(350, 220);
        Frame(() =>
        {
            var list = ImGui.GetWindowDrawList();
            var original = Io.MousePos;
            var first = 0;
            UiScale.Begin(new Vector2(10), scale);
            try
            {
                UiScale.Track(list);
                var layout = Io.MousePos;
                var delta = Io.MouseDelta;
                var text = "Caption";
                TextInput.Draw("##single", new Rect(40, 20, 200, 30), ref text, 64, TextStyle.Body, Vector4.One, Vector4.One, out _);
                TextInput.DrawMultiline("##multi", new Rect(40, 60, 200, 70), ref text, 64, Vector4.One, Vector4.One, out _);
                Assert.Equal(layout, Io.MousePos);
                Assert.Equal(delta, Io.MouseDelta);
                first = list.VtxBuffer.Size;
                new Painter(list).Divider(new Vector2(20.3f, 160.2f), new Vector2(201.7f, 160.2f), Vector4.One);
            }
            finally { UiScale.End(); }
            Assert.Equal(original, Io.MousePos);
            Assert.Equal(first + 4, list.VtxBuffer.Size);
            var vertices = (ImDrawVert*)list.VtxBuffer.Data + first;
            for (var i = 0; i < 4; i++)
            {
                var point = vertices[i].pos;
                Assert.Equal(MathF.Round(point.X), point.X, 3);
                Assert.Equal(MathF.Round(point.Y), point.Y, 3);
            }
            Assert.Equal(MathF.Max(1f, MathF.Round(scale)), vertices[2].pos.Y - vertices[0].pos.Y, 3);
        });
    }

    private static void Frame(Action draw)
    {
        ImGui.NewFrame();
        ImGui.SetNextWindowPos(Vector2.Zero);
        ImGui.SetNextWindowSize(new Vector2(600, 300));
        ImGui.Begin("Input", ImGuiWindowFlags.NoDecoration);
        draw();
        ImGui.End();
        ImGui.Render();
    }

    private ControlContext Context(Rect box, string id, bool enabled = true) =>
        new(new Painter(ImGui.GetWindowDrawList()), Themes.Dark, box, id, _input, new Rect(0, 0, 600, 300), enabled: enabled);

    [Fact]
    public void Large_finite_slider_ranges_keep_values_and_geometry_finite()
    {
        var limits = new SliderRange(-3e38f, 3e38f, 1e30f, null, "");
        Assert.InRange(limits.Snap(1e38f), 0.99e38f, 1.01e38f);
        var value = 2e38f;
        var pair = new Vector2(-2e38f, 2e38f);
        var slider = new FloatSliderControl(limits);
        var range = new RangeSliderControl(limits);
        Frame(() =>
        {
            slider.Draw(Context(new Rect(10, 10, 300, 26), "large"), ref value);
            range.Draw(Context(new Rect(10, 50, 300, 26), "large-range"), ref pair);
        });
        Assert.True(AllVerticesFinite());
        Assert.Equal(2e38f, value);
    }

    // B2: a track narrower than two thumb radii must not throw.
    [Fact]
    public void A_slider_on_a_very_narrow_track_draws_without_throwing()
    {
        var box = new Rect(10, 10, 4, 26);
        var slider = new FloatSliderControl(new SliderRange(0, 10, 0, null, ""));
        var range = new RangeSliderControl(new SliderRange(0, 10, 0, null, ""));
        var value = 5f;
        var pair = new Vector2(2, 8);
        Frame(() =>
        {
            slider.Draw(Context(box, "s"), ref value);
            range.Draw(Context(box, "r"), ref pair);
        });
        Assert.Equal(5f, value);
    }

    // B1: SliderView with an empty range draws no NaN and keeps the value.
    [Fact]
    public void A_slider_with_an_empty_range_draws_finite_geometry()
    {
        var box = new Rect(10, 10, 300, 26);
        var value = 3f;
        Frame(() => SliderView.Draw(Context(box, "s"), new SliderRange(3, 3, 0, null, ""), ref value, new TextCache<float>(v => v.ToString())));
        Assert.Equal(3f, value);
        Assert.True(AllVerticesFinite());
    }

    // B3: whole numbers above 2^24 survive Sanitize and Draw without input.
    [Fact]
    public void An_int_slider_keeps_large_values_exact()
    {
        var control = (IntSliderControl)new SliderAttribute(0, int.MaxValue).CreateControl(typeof(int));
        var value = 16_777_217;
        control.Sanitize(ref value);
        Assert.Equal(16_777_217, value);
        Frame(() => control.Draw(Context(new Rect(10, 10, 300, 26), "i"), ref value));
        Assert.Equal(16_777_217, value);
    }

    // B3: fractional limits with no whole number between them are a normal row error, not a crash on load.
    [Fact]
    public void An_int_slider_without_a_whole_number_in_range_is_refused()
    {
        Assert.Throws<NotSupportedException>(() => new SliderAttribute(0.2f, 0.8f).CreateControl(typeof(int)));
        var control = (IntSliderControl)new SliderAttribute(0.2f, 1.8f).CreateControl(typeof(int));
        var value = -5;
        control.Sanitize(ref value);
        Assert.Equal(1, value);
        value = 9;
        control.Sanitize(ref value);
        Assert.Equal(1, value);
    }

    // N4: an int number box stays inside fractional limits.
    [Fact]
    public void An_int_number_box_stays_inside_fractional_limits()
    {
        var control = (NumberControl<int>)new NumberAttribute(0.2, 1.8).CreateControl(typeof(int));
        var value = -10;
        control.Sanitize(ref value);
        Assert.Equal(1, value);
        value = 10;
        control.Sanitize(ref value);
        Assert.Equal(1, value);
        Assert.Throws<NotSupportedException>(() => new NumberAttribute(0.2, 0.8).CreateControl(typeof(int)));
    }

    // N20: NaN and infinity are not numbers a user can type.
    [Theory]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("-Infinity")]
    [InlineData("∞")]
    public void A_number_box_rejects_text_that_is_not_finite(string text) =>
        Assert.False(NumberControl<double>.TryRead(text, out _));

    // N34: a step that isn't a finite positive number is refused.
    [Fact]
    public void Slider_and_number_steps_must_be_finite()
    {
        foreach (var step in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            Assert.Throws<NotSupportedException>(() => new SliderAttribute(0, 100) { Step = step }.CreateControl(typeof(float)));
        foreach (var step in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            Assert.Throws<NotSupportedException>(() => new NumberAttribute(0, 100) { Step = step }.CreateControl(typeof(double)));
    }

    // N13: two handles on the same spot: dragging right moves the high one.
    [Fact]
    public void A_range_slider_with_both_handles_at_the_minimum_can_be_dragged()
    {
        var box = new Rect(10, 10, 400, 26);
        var control = new RangeSliderControl(new SliderRange(0, 300, 0, null, ""));
        var value = Vector2.Zero;
        void Draw() => control.Draw(Context(box, "range"), ref value);
        Io.AddMousePosEvent(box.X + 2f, box.Center.Y);
        Frame(Draw);
        Frame(Draw);
        Io.AddMouseButtonEvent(0, true);
        Frame(Draw);
        Io.AddMousePosEvent(box.X + 120f, box.Center.Y);
        Frame(Draw);
        Io.AddMouseButtonEvent(0, false);
        Frame(Draw);
        Assert.Equal(0f, value.X);
        Assert.True(value.Y > 0f, $"high handle stayed at {value.Y}");
    }

    // N27: items that changed order while closed: the highlight opens on the selected item.
    [Fact]
    public void A_text_dropdown_opens_on_the_selected_item_after_its_items_moved()
    {
        var box = new Rect(10, 10, 300, 30);
        string[] items = ["Legit", "Rage"];
        var control = new TextDropdownControl(() => items);
        var value = "Rage";
        void Draw() => control.Draw(Context(box, "pick"), ref value);
        Io.AddMousePosEvent(box.Center.X, box.Center.Y);
        Frame(Draw);
        Frame(Draw);
        items = ["Rage", "Legit"];
        Io.AddMouseButtonEvent(0, true);
        Frame(Draw);
        Io.AddMouseButtonEvent(0, false);
        Frame(Draw);
        Frame(Draw);
        Io.AddKeyEvent(ImGuiKey.Enter, true);
        Frame(Draw);
        Io.AddKeyEvent(ImGuiKey.Enter, false);
        Frame(Draw);
        Assert.Equal("Rage", value);
    }

    // N25: a focused range slider moves with + and - like the plain slider.
    [Fact]
    public void A_range_slider_moves_with_the_keyboard()
    {
        var box = new Rect(25, 30, 200, 36);
        var control = new RangeSliderControl(new SliderRange(0, 10, 1, null, ""));
        var value = new Vector2(2, 5);
        void Draw() => control.Draw(Context(box, "range"), ref value);
        Frame(Draw);
        Io.AddKeyEvent(ImGuiKey.Tab, true);
        Frame(Draw);
        Io.AddKeyEvent(ImGuiKey.Tab, false);
        Frame(Draw);
        Io.AddKeyEvent(ImGuiKey.KeypadAdd, true);
        Frame(Draw);
        Io.AddKeyEvent(ImGuiKey.KeypadAdd, false);
        Frame(Draw);
        Assert.Equal(new Vector2(2, 6), value);
        Io.AddKeyEvent(ImGuiKey.KeypadSubtract, true);
        Frame(Draw);
        Io.AddKeyEvent(ImGuiKey.KeypadSubtract, false);
        Frame(Draw);
        Assert.Equal(new Vector2(2, 5), value);
    }

    // Both handles on one spot: the first - picks the low handle, and it stays picked.
    [Fact]
    public void A_range_slider_on_one_spot_keeps_the_handle_the_first_key_picked()
    {
        var box = new Rect(25, 30, 200, 36);
        var control = new RangeSliderControl(new SliderRange(0, 100, 1, null, ""));
        var value = new Vector2(50, 50);
        void Draw() => control.Draw(Context(box, "range"), ref value);
        void Press(ImGuiKey key)
        {
            Io.AddKeyEvent(key, true);
            Frame(Draw);
            Io.AddKeyEvent(key, false);
            Frame(Draw);
        }
        Frame(Draw);
        Press(ImGuiKey.Tab);
        Press(ImGuiKey.KeypadSubtract);
        Press(ImGuiKey.KeypadSubtract);
        Assert.Equal(new Vector2(48, 50), value);
    }

    private sealed class Meters
    {
        [Progress(0, 2_000_000_000_000f, Format = "0")] public double Bytes = 1_234_567_890_123;
        [Progress(0, int.MaxValue)] public int Count = 16_777_217;
    }

    // N18: a progress bar shows int and double values without going through float.
    [Fact]
    public void Progress_text_keeps_int_and_double_precision()
    {
        var settings = new Meters();
        var model = MenuModel.Build(settings);
        var bytes = model.AllRows.Single(r => r.Member?.Name == nameof(Meters.Bytes));
        var count = model.AllRows.Single(r => r.Member?.Name == nameof(Meters.Count));
        Assert.Equal("1234567890123", ((ProgressControl)bytes.Control).TextOf(bytes.Member!.Get()));
        Assert.Equal("16777217", ((ProgressControl)count.Control).TextOf(count.Member!.Get()));
        settings.Bytes = 1e300;
        Assert.DoesNotContain("∞", ((ProgressControl)bytes.Control).TextOf(bytes.Member!.Get()));
    }

    // N24 (progress part): the value is data, not text to translate.
    [Fact]
    public void Progress_values_are_not_translated()
    {
        var asked = new ConcurrentBag<string>();
        _app.Translate = text => { asked.Add(text); return "T:" + text; };
        var settings = new Meters { Count = 42 };
        var model = MenuModel.Build(settings);
        var count = model.AllRows.Single(r => r.Member?.Name == nameof(Meters.Count));
        Frame(() => ((UnboundControl)count.Control).Draw(Context(new Rect(10, 10, 300, 26), "p"), count.Member));
        Assert.DoesNotContain("42", asked);
    }

    // N21: a locked text area shows the stored text as it is.
    [Fact]
    public void A_locked_text_area_does_not_translate_the_users_text()
    {
        var asked = new ConcurrentBag<string>();
        _app.Translate = text => { asked.Add(text); return "T:" + text; };
        var text = "my private note";
        Frame(() => Context(new Rect(10, 10, 300, 80), "area", enabled: false).TextArea(new Rect(10, 10, 300, 80), ref text));
        Assert.DoesNotContain("my private note", asked);
    }

    internal static unsafe bool AllVerticesFinite()
    {
        var data = ImGui.GetDrawData();
        for (var i = 0; i < data.CmdListsCount; i++)
        {
            var list = data.CmdLists[i];
            for (var v = 0; v < list.VtxBuffer.Size; v++)
            {
                var position = list.VtxBuffer[v].pos;
                if (!float.IsFinite(position.X) || !float.IsFinite(position.Y)) return false;
            }
        }
        return true;
    }
}

// The code-page widgets (Ui).
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class WidgetEdgeCaseTests : IDisposable
{
    private sealed class Sample
    {
        [Toggle] public bool On;
    }

    [Flags]
    private enum Parts { None = 0, A = 1, B = 2, C = 4 }

    private const float Top = 72f, SlotX = 272f;

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-auditwidgets-{Guid.NewGuid():N}");

    public WidgetEdgeCaseTests()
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

    private LaniakeaApp<Sample> App(Func<string, string?>? translate = null) => LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
    {
        Title = "auditwidgets-" + Guid.NewGuid().ToString("N"),
        ConfigsFolder = _folder,
        ErrorDialog = ErrorDialog.Never,
        Translate = translate,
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

    // B1: inverted or empty ranges from code don't fault the panel; the value lands on min.
    [Theory]
    [InlineData(16777217, 16777219)]
    [InlineData(-16777219, -16777217)]
    public void Code_page_integer_slider_keeps_exact_bounds(int min, int max)
    {
        using var app = App();
        int below = int.MinValue, above = int.MaxValue;
        var frame = Start(app, ui =>
        {
            ui.Slider("Below", ref below, min, max);
            ui.Slider("Above", ref above, min, max);
        });
        Frame(frame);
        Assert.Equal(min, below);
        Assert.Equal(max, above);
    }

    [Fact]
    public void Code_page_sliders_and_number_boxes_accept_empty_or_inverted_ranges()
    {
        using var app = App();
        float a = 5f, b = 5f, n = 5f;
        int c = 5, d = 5, m = 5;
        var reached = 0;
        var frame = Start(app, ui =>
        {
            ui.Slider("A", ref a, 10f, 0f);
            ui.Slider("B", ref b, 2f, 2f);
            ui.Slider("C", ref c, 10, 0);
            ui.Slider("D", ref d, 2, 2);
            ui.Number("N", ref n, 10f, 0f);
            ui.Number("M", ref m, 10, 0);
            reached++;
        });
        Frame(frame);
        Assert.True(reached >= 3, "the panel stopped before its last widget");
        Assert.Equal((10f, 2f, 10, 2, 10f, 10), (a, b, c, d, n, m));
        Assert.True(ControlEdgeCaseTests.AllVerticesFinite());
    }

    // N3: a saved value outside the range is corrected in the Saved<T> as well, not only on screen.
    [Fact]
    public void A_saved_slider_writes_the_corrected_value_back()
    {
        using var app = App();
        var volume = app.Saved("volume", 5f);
        var changed = false;
        var frame = Start(app, ui => changed |= ui.Slider("Volume", volume, 0f, 1f));
        Assert.Equal(1f, volume.Value);
        Assert.True(changed);
    }

    // N22: a [Flags] enum keeps its combination.
    [Fact]
    public void A_flags_dropdown_keeps_combined_values()
    {
        using var app = App();
        var parts = Parts.A | Parts.B;
        var changed = false;
        var frame = Start(app, ui => changed |= ui.Dropdown("Parts", ref parts));
        Frame(frame);
        Assert.Equal(Parts.A | Parts.B, parts);
        Assert.False(changed);
    }

    // N6: a constant series far from zero draws a flat line, not NaN geometry.
    [Fact]
    public void A_graph_of_large_constant_values_draws_finite_geometry()
    {
        using var app = App();
        var values = new float[] { 100_000_000f, 100_000_000f };
        var frame = Start(app, ui => ui.Graph("Memory", values));
        Frame(frame);
        Assert.True(ControlEdgeCaseTests.AllVerticesFinite());
    }

    // N24 (graph and table part): numbers and cells are data, only titles are translated.
    [Fact]
    public void Graph_values_and_table_cells_are_not_translated()
    {
        var asked = new ConcurrentBag<string>();
        using var app = App(text => { asked.Add(text); return null; });
        var rows = new[] { "Alice" };
        var columns = new[] { new TableColumn<string>("Name", row => row) };
        var selected = -1;
        var frame = Start(app, ui =>
        {
            ui.Graph("Fps", new float[] { 40, 42 });
            ui.Table("t", rows, columns, ref selected);
        });
        Frame(frame);
        Assert.Contains("Name", asked);
        Assert.DoesNotContain("42", asked);
        Assert.DoesNotContain("Alice", asked);
    }

    // N5: the limit counts characters, not UTF-8 bytes.
    [Fact]
    public void Text_box_max_length_counts_characters()
    {
        using var app = App();
        var umlauts = "";
        var plain = "";
        var frame = Start(app, ui =>
        {
            ui.TextBox("Umlauts", ref umlauts, maxLength: 4);
            ui.TextBox("Plain", ref plain, maxLength: 4);
        });
        Type(frame, new Vector2(SlotX + 60f, Top + 13f), "äöüßx");
        Assert.Equal("äöüß", umlauts);
        Type(frame, new Vector2(SlotX + 60f, Top + 26f + 8f + 13f), "abcde");
        Assert.Equal("abcd", plain);
    }

    private static void Type(LaniakeaFrame frame, Vector2 box, string text)
    {
        var io = ImGui.GetIO();
        Click(frame, box);
        io.AddInputCharactersUTF8(text);
        Frame(frame);
        Frame(frame);
    }
}
