using System.Numerics;
using System.Text.Json.Nodes;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>C2: a [Button] that writes settings is reported, counted, snapshotted and saved.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class ButtonChangeTests : IDisposable
{
    private sealed class Settings
    {
        [Section("Actions")]
        [Button("Apply")]
        public void Apply()
        {
            Enabled = true;
            Amount = 42f;
        }

        [Toggle(OnChange = nameof(EnabledChanged))] public bool Enabled;
        [Slider(0, 100, OnChange = nameof(AmountChanged))] public float Amount;

        public int EnabledChanges;
        public int AmountChanges;

        [Button("Nothing")] public void Nothing() { }

        private void EnabledChanged(bool value) => EnabledChanges++;
        private void AmountChanged(float value) => AmountChanges++;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-button-{Guid.NewGuid():N}");

    public ButtonChangeTests()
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

    private LaniakeaOptions Options => new()
    {
        Title = "button-" + Guid.NewGuid().ToString("N"),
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

    // The default theme's first card starts at this page position; rows are one RowHeight + RowGap apart.
    private static Vector2 RowCenter(int index)
    {
        var t = Themes.Dark;
        var window = new Vector2((1920f - t.WindowWidth) * 0.5f, (1080f - t.WindowHeight) * 0.5f);
        var cardX = window.X + t.SidebarWidth + t.WorkspacePaddingX;
        var cardY = window.Y + t.TopBarHeight + t.WorkspacePaddingTop;
        var x = cardX + t.CardPaddingX + (t.LeftColumnWidth - t.CardPaddingX * 2f) * 0.5f;
        var y = cardY + t.CardHeaderHeight + index * (t.RowHeight + t.RowGap) + t.RowHeight * 0.5f;
        return new(x, y);
    }

    [Fact]
    public void A_button_that_changes_two_settings_reports_both_once_and_saves_them()
    {
        var options = Options;
        var settings = new Settings();
        var app = LaniakeaMenu.Create(settings, options);
        var changes = new List<SettingChange>();
        app.Changed += changes.Add;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);

        Click(frame, RowCenter(0));

        Assert.True(settings.Enabled);
        Assert.Equal(42f, settings.Amount);
        Assert.Equal(["Enabled", "Amount"], changes.Select(change => change.Name));
        Assert.All(changes, change => Assert.Equal(ChangeReason.User, change.Reason));
        Assert.Equal((1, 1), (settings.EnabledChanges, settings.AmountChanges));
        Assert.Equal(2, app.Version);

        var old = app.Snapshot();
        Assert.False(old.Enabled);
        Assert.Equal(0f, old.Amount);
        Frame(frame); // the snapshot was asked for: it is remade between frames
        var copy = app.Snapshot();
        Assert.True(copy.Enabled);
        Assert.Equal(42f, copy.Amount);

        Click(frame, RowCenter(3)); // a button that changes nothing reports nothing
        Assert.Equal(2, changes.Count);
        Assert.Equal(2, app.Version);
        app.Dispose();

        var saved = JsonNode.Parse(File.ReadAllText(options.SettingsFile!))!["settings"]!.AsObject();
        Assert.True(saved["Enabled"]!.GetValue<bool>());
        Assert.Equal(42f, saved["Amount"]!.GetValue<float>());
    }
}
