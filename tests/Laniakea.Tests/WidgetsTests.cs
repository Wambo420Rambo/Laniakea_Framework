using System.Numerics;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>Number box, text area, date, time, table, graph, tree, right-click menu and dialogs.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class WidgetsTests : IDisposable
{
    private sealed class Sample
    {
        [Toggle] public bool On;
        [Number(0, 100, Step = 5)] public int Delay = 50;
        [Number(0.5, 2)] public float Zoom = 1f;
        [Text(Lines = 3, MaxLength = 200)] public string Notes = "";
        [Date] public DateOnly Day = new(2026, 12, 6);
        [Date] public DateTime When = new(2026, 12, 6, 20, 15, 0);
        [Time] public TimeOnly At = new(20, 0);
        [Time(Seconds = true)] public TimeSpan Span = TimeSpan.FromMinutes(90);
    }

    // A panel at (40, 40), 400 wide: content starts at (50, 72); a row's control slot is x 272–430.
    private const float Left = 50f, Top = 72f, SlotX = 272f, SlotRight = 430f;

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-widgets-{Guid.NewGuid():N}");

    public WidgetsTests()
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
        Title = "widgets-" + Guid.NewGuid().ToString("N"),
        ConfigsFolder = _folder,
        AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
    });

    private static LaniakeaFrame Start(LaniakeaApp<Sample> app, Action<Ui> draw, float height = 400f)
    {
        app.Panels.Add("Test", draw, new Vector2(40, 40), new Vector2(400, height)).BringToFront();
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

    private static void Type(LaniakeaFrame frame, Vector2 box, string text)
    {
        var io = ImGui.GetIO();
        Click(frame, box);
        io.AddKeyEvent(ImGuiKey.ModCtrl, true);
        io.AddKeyEvent(ImGuiKey.A, true);
        Frame(frame);
        io.AddKeyEvent(ImGuiKey.A, false);
        io.AddKeyEvent(ImGuiKey.ModCtrl, false);
        io.AddInputCharactersUTF8(text);
        Frame(frame);
        Frame(frame);
    }

    [Fact]
    public void Number_box_steps_types_and_stays_in_range()
    {
        var app = App();
        var value = 10;
        var amount = 1.5f;
        var frame = Start(app, ui =>
        {
            ui.Number("Count", ref value, 0, 20, 5);
            ui.Number("Amount", ref amount, 0f, 10f, 0.5f);
        });
        var y = Top + 13f;
        Click(frame, new Vector2(SlotRight - 10f, y)); // +
        Assert.Equal(15, value);
        Click(frame, new Vector2(SlotRight - 10f, y));
        Assert.Equal(20, value); // capped
        Click(frame, new Vector2(SlotX + 10f, y)); // -
        Assert.Equal(15, value);

        Type(frame, new Vector2(SlotX + 60f, y), "7");
        Assert.Equal(7, value);
        Type(frame, new Vector2(SlotX + 60f, y), "99");
        Assert.Equal(20, value);
        Type(frame, new Vector2(SlotX + 60f, Top + 26f + 8f + 13f), "2.25");
        Assert.Equal(2.25f, amount);
        app.Dispose();

        Assert.True(NumberControl<int>.TryRead(" 12 ", out var twelve) && twelve == 12);
        Assert.False(NumberControl<int>.TryRead("abc", out _));
    }

    // 99 typed into 0-20 keeps 20, and once the box lets go
    // of the keyboard it shows 20 too (it used to keep showing 99).
    [Fact]
    public void A_number_typed_out_of_range_shows_the_kept_value_after_typing()
    {
        var app = App();
        var value = 10;
        var frame = Start(app, ui => ui.Number("Count", ref value, 0, 20, 5));
        var box = new Vector2(SlotX + 60f, Top + 13f);

        Type(frame, box, "99");
        Assert.Equal(20, value);
        Click(frame, new Vector2(1500f, 900f)); // somewhere else: the box lets go
        Frame(frame);

        // Back in the box: End, Backspace. "20" becomes "2"; the stale "99" would have become "9".
        Click(frame, box);
        var io = ImGui.GetIO();
        foreach (var key in new[] { ImGuiKey.End, ImGuiKey.Backspace })
        {
            io.AddKeyEvent(key, true);
            Frame(frame);
            io.AddKeyEvent(key, false);
            Frame(frame);
        }

        Assert.Equal(2, value);
        app.Dispose();
    }

    [Fact]
    public void Attributes_make_the_new_controls_and_keep_values_sane()
    {
        Assert.IsType<NumberControl<int>>(new NumberAttribute(0, 1).CreateControl(typeof(int)));
        Assert.IsType<NumberControl<double>>(new NumberAttribute(0, 1).CreateControl(typeof(double)));
        Assert.Throws<NotSupportedException>(() => new NumberAttribute(5, 1).CreateControl(typeof(int)));
        Assert.Throws<NotSupportedException>(() => new NumberAttribute(0, 1).CreateControl(typeof(string)));
        Assert.IsType<TextAreaControl>(new TextAttribute { Lines = 3 }.CreateControl(typeof(string)));
        Assert.IsType<TextControl>(new TextAttribute().CreateControl(typeof(string)));
        Assert.IsType<DateControl>(new DateAttribute().CreateControl(typeof(DateOnly)));
        Assert.IsType<DateTimeControl>(new DateAttribute().CreateControl(typeof(DateTime)));
        Assert.IsType<TimeControl>(new TimeAttribute().CreateControl(typeof(TimeOnly)));
        Assert.IsType<TimeSpanControl>(new TimeAttribute().CreateControl(typeof(TimeSpan)));

        var number = new NumberControl<int>(new NumberRange(0, 100, 5));
        var big = 500;
        number.Sanitize(ref big);
        Assert.Equal(100, big);
        var span = TimeSpan.FromHours(30);
        new TimeSpanControl().Sanitize(ref span);
        Assert.Equal(TimeSpan.Zero, span);

        Assert.True(TimeControl.TryRead("9:05", out var time) && time == new TimeOnly(9, 5));
        Assert.True(TimeControl.TryRead("14:30:15", out time) && time == new TimeOnly(14, 30, 15));
        Assert.False(TimeControl.TryRead("25:00", out _));
    }

    [Fact]
    public void A_settings_class_with_the_new_attributes_saves_and_loads()
    {
        var app = App();
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        app.Set(s =>
        {
            (s.Delay, s.Notes, s.Day) = (35, "a\nb", new DateOnly(2027, 1, 2));
            (s.At, s.Span) = (new TimeOnly(7, 45), TimeSpan.FromMinutes(5));
        });
        Frame(frame);
        Frame(frame);
        app.Dispose();

        var back = new Sample();
        var again = LaniakeaMenu.Create(back, new LaniakeaOptions { Title = "w2", ConfigsFolder = _folder, AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json") });
        again.Attach(new FakeBackend());
        Assert.Equal(35, back.Delay);
        Assert.Equal("a\nb", back.Notes);
        Assert.Equal(new DateOnly(2027, 1, 2), back.Day);
        Assert.Equal(new TimeOnly(7, 45), back.At);
        Assert.Equal(TimeSpan.FromMinutes(5), back.Span);
        again.Dispose();
    }

    [Fact]
    public void Text_area_takes_several_lines_and_time_box_takes_typed_times()
    {
        var app = App();
        var text = "";
        var time = new TimeOnly(8, 0);
        var frame = Start(app, ui =>
        {
            ui.TextArea("Notes", ref text, 3);
            ui.Time("At", ref time);
        });
        // Label line (about 17 px + gap), then the box 3×18+12 = 66 tall.
        Type(frame, new Vector2(Left + 100f, Top + 40f), "hello");
        Assert.Equal("hello", text);
        var timeY = Top + 17f + 8f + 66f + 8f + 13f;
        Type(frame, new Vector2(SlotX + 60f, timeY), "21:30");
        Assert.Equal(new TimeOnly(21, 30), time);
        app.Dispose();
    }

    [Fact]
    public void Date_field_opens_a_calendar_and_picks_a_day()
    {
        var app = App();
        var date = new DateOnly(2026, 12, 6);
        var frame = Start(app, ui => ui.Date("Day", ref date));
        Click(frame, new Vector2(SlotX + 40f, Top + 13f));
        // The calendar: right-aligned under the field, 216 wide; days start 10 + 26 + 20 below its top.
        var popupX = SlotRight - 216f;
        var gridTop = Top + 26f + 4f + 10f + 26f + 20f;
        // December 2026 starts on a Tuesday (column 1): the 1st is at column 1, row 0.
        Click(frame, new Vector2(popupX + 10f + 1 * 28f + 14f, gridTop + 14f));
        Assert.Equal(new DateOnly(2026, 12, 1), date);

        Click(frame, new Vector2(SlotX + 40f, Top + 13f));
        Click(frame, new Vector2(SlotRight - 10f - 13f, Top + 26f + 4f + 10f + 13f)); // next month
        // January 2027 starts on a Friday (column 4).
        Click(frame, new Vector2(popupX + 10f + 4 * 28f + 14f, gridTop + 14f));
        Assert.Equal(new DateOnly(2027, 1, 1), date);
        app.Dispose();
    }
}
