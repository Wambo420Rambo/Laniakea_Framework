using System.Numerics;
using System.Runtime.InteropServices;
using ImGuiNET;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Laniakea.Tests;

[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class AttachContractTests : IDisposable
{
    private sealed class Plain { [Toggle] public bool Toggle; }

    private readonly IntPtr _context;
    private readonly IntPtr _ini;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-attach-contract-{Guid.NewGuid():N}");

    public unsafe AttachContractTests()
    {
        Directory.CreateDirectory(_folder);
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        _ini = Marshal.StringToHGlobalAnsi(Path.Combine(_folder, "host-layout.ini"));
        var io = ImGui.GetIO();
        io.NativePtr->IniFilename = (byte*)_ini;
        io.DisplaySize = new Vector2(1024, 768);
        io.DeltaTime = 1f / 60f;
        io.Fonts.AddFontDefault(); // existing host font; intentionally not a Laniakea-ready font
        UploadFonts(io);
    }

    public unsafe void Dispose()
    {
        ImGui.GetIO().NativePtr->IniFilename = null;
        ImGui.DestroyContext(_context);
        Marshal.FreeHGlobal(_ini);
        Directory.Delete(_folder, recursive: true);
    }

    private LaniakeaOptions Options(Action<DrawContext>? onDraw = null) => new()
    {
        Title = "Attach contract " + Guid.NewGuid().ToString("N"),
        AutoSave = false,
        SingleInstance = false,
        DataDirectory = _folder,
        ErrorDialog = ErrorDialog.Never,
        OnDraw = onDraw,
    };

    private static void UploadFonts(ImGuiIOPtr io)
    {
        io.Fonts.GetTexDataAsRGBA32(out IntPtr _, out int _, out int _);
        io.Fonts.SetTexID((IntPtr)1);
    }

    private sealed class Backend(bool busyAtAttach = false) : ILaniakeaBackend
    {
        private Action? _pending;
        public int FontRequests;
        public int Created;
        public int Destroyed;
        public int Closes;

        public bool RebuildFonts(Action addFonts)
        {
            FontRequests++;
            if ((busyAtAttach && FontRequests == 1) || _pending is not null) return false;
            _pending = addFonts;
            return true;
        }

        public unsafe void BeforeFrame()
        {
            if (_pending is not { } addFonts) return;
            _pending = null;
            var io = ImGui.GetIO();
            io.Fonts.Clear();
            io.NativePtr->FontDefault = null;
            addFonts();
            UploadFonts(io);
        }

        public IntPtr CreateTexture(ReadOnlySpan<byte> rgba, int width, int height) => 7 + Created++;
        public void DestroyTexture(IntPtr texture) => Destroyed++;
        public void Close() => Closes++;
    }

    private static void Draw(Backend backend, LaniakeaFrame frame)
    {
        backend.BeforeFrame();
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    [Fact]
    public void A_busy_host_gets_the_initial_fonts_later_without_duplicate_requests()
    {
        var backend = new Backend(busyAtAttach: true);
        var draws = 0;
        using var app = LaniakeaMenu.Create(new Plain(), Options(_ => draws++));
        var frame = app.Attach(backend);

        for (var i = 0; i < 6; i++) Draw(backend, frame);

        Assert.Equal(2, backend.FontRequests);
        Assert.True(draws > 0);
        Assert.Null(app.Error);
    }

    [Fact]
    public unsafe void Attach_leaves_the_host_ini_filename_alone_even_after_dispose()
    {
        var backend = new Backend();
        using var app = LaniakeaMenu.Create(new Plain(), Options());
        var frame = app.Attach(backend);
        Draw(backend, frame);
        var beforeDispose = (IntPtr)ImGui.GetIO().NativePtr->IniFilename;
        app.Dispose();

        Assert.Equal(_ini, beforeDispose);
        Assert.Equal(_ini, (IntPtr)ImGui.GetIO().NativePtr->IniFilename);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Disposing_inside_on_draw_keeps_the_texture_until_the_host_consumes_the_frame_and_skips_panels(bool explicitCompletion)
    {
        var backend = new Backend();
        var imagePath = Path.Combine(_folder, "tile.png");
        using (var picture = new Image<Rgba32>(2, 2, new Rgba32(100, 50, 20, 255)))
            picture.SaveAsPng(imagePath);
        var panelCalls = 0;
        LaniakeaApp<Plain>? owner = null;
        using var app = owner = LaniakeaMenu.Create(new Plain(), Options(draw =>
        {
            draw.Picture(imagePath, new(5, 5, 50, 50));
            owner!.Dispose();
        }));
        app.Panels.Add("Later", _ => panelCalls++).ShowsWhenClosed = true;
        var frame = app.Attach(backend);

        backend.BeforeFrame();
        ImGui.NewFrame();
        frame.Draw();
        int stillInDraw = backend.Destroyed;
        app.Dispose(); // outside Draw, but a pending close is still not a safe point
        frame.Draw(); // still the same ImGui frame
        ImGui.Render();

        try
        {
            Assert.Equal(1, backend.Created);
            Assert.Equal(0, stillInDraw);
            Assert.Equal(0, backend.Destroyed);
            Assert.False(app.Closed.IsCompleted);
            Assert.True(frame.IsRunning); // the legacy loop must be able to supply a safe point
            Assert.Equal(0, panelCalls);

            if (explicitCompletion) frame.CompleteFrame(); // host consumed or discarded the data
            else Draw(backend, frame); // next ImGui frame in an older host loop

            Assert.Equal(1, backend.Destroyed);
            Assert.Equal(1, backend.Closes);
            Assert.False(frame.IsRunning);
            Assert.True(app.Closed.IsCompletedSuccessfully);
        }
        finally { frame.CompleteFrame(); }
    }

    [Fact]
    public void A_first_dispose_at_the_hosts_safe_point_finishes_without_another_frame()
    {
        var backend = new Backend();
        var imagePath = Path.Combine(_folder, "safe.png");
        using (var picture = new Image<Rgba32>(2, 2)) picture.SaveAsPng(imagePath);
        using var app = LaniakeaMenu.Create(new Plain(), Options(draw => draw.Picture(imagePath, new(5, 5, 50, 50))));
        var frame = app.Attach(backend);

        Draw(backend, frame); // no real renderer: the host discards the frame data
        Assert.Equal(1, backend.Created);
        app.Dispose(); // no pending reentrant close and no outstanding DrawData

        Assert.False(frame.IsRunning);
        Assert.True(app.Closed.IsCompletedSuccessfully);
        Assert.Equal(1, backend.Destroyed);
    }

    [Fact]
    public void Attached_frame_methods_refuse_the_wrong_thread()
    {
        using var app = LaniakeaMenu.Create(new Plain(), Options());
        var frame = app.Attach(new Backend());
        Exception? drawError = null, completeError = null;
        var worker = new Thread(() =>
        {
            drawError = Record.Exception(frame.Draw);
            completeError = Record.Exception(frame.CompleteFrame);
        }) { IsBackground = true };
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromSeconds(5)));
        Assert.IsType<InvalidOperationException>(drawError);
        Assert.IsType<InvalidOperationException>(completeError);
    }

    [Fact]
    public void Closing_a_texture_free_frame_stops_before_later_rendering_and_completes_the_legacy_loop()
    {
        var backend = new Backend();
        var draws = 0;
        using var app = LaniakeaMenu.Create(new Plain(), Options(_ => draws++));
        var frame = app.Attach(backend);
        app.Stop();

        Draw(backend, frame);

        Assert.Equal(0, draws);
        Assert.True(app.Closed.IsCompletedSuccessfully);
        Assert.False(frame.IsRunning);
        Assert.Equal(1, backend.Closes);
    }

    public sealed class BadLayoutAttribute([System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        : ControlAttribute<BadLayoutControl>(line);

    public sealed class BadLayoutControl : Control<bool>
    {
        internal static int Calls;
        public override float Height(Theme theme)
        {
            Calls++;
            throw new InvalidOperationException("test custom Height");
        }

        public override void Draw(ControlContext context, ref bool value) { }
    }

    private sealed class LayoutSettings
    {
        [Page("Broken layout")]
        [BadLayout] public bool Toggle;
    }

    private sealed class BrokenMetrics : Control<bool>
    {
        public int WidthCalls, CardCalls;
        public override float Height(Theme theme) => float.NaN;
        public override bool Wide
        {
            get
            {
                WidthCalls++;
                throw new InvalidOperationException("test width");
            }
        }
        public override bool FillsCard
        {
            get
            {
                CardCalls++;
                throw new InvalidOperationException("test card");
            }
        }
        public override void Draw(ControlContext context, ref bool value) { }
    }

    [Fact]
    public void Each_broken_metric_is_cut_off_with_its_own_layout_fallback()
    {
        var backend = new Backend();
        using var app = LaniakeaMenu.Create(new Plain(), Options());
        var reports = 0;
        app.ErrorReported += _ => reports++;
        app.Attach(backend);
        var control = new BrokenMetrics();

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(Themes.Dark.RowHeight, control.LayoutHeight(Themes.Dark, "Metrics"));
            Assert.False(control.LayoutWide("Metrics"));
            Assert.False(control.LayoutFillsCard("Metrics"));
        }

        Assert.Equal(1, control.WidthCalls);
        Assert.Equal(1, control.CardCalls);
        Assert.Equal(3, reports);
        Assert.Null(app.Error);
    }

    [Fact]
    public void A_broken_custom_height_is_reported_once_and_uses_a_fallback()
    {
        var backend = new Backend();
        using var app = LaniakeaMenu.Create(new LayoutSettings(), Options());
        BadLayoutControl.Calls = 0;
        var reports = 0;
        app.ErrorReported += _ => reports++;
        var frame = app.Attach(backend);

        for (var i = 0; i < 3; i++) Draw(backend, frame);

        Assert.True(frame.IsRunning);
        Assert.Null(app.Error);
        Assert.Equal(1, BadLayoutControl.Calls);
        Assert.Equal(1, reports);
        Assert.Equal(0, backend.Closes);
    }
}
