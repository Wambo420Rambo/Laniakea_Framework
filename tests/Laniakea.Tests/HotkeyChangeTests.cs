using System.Numerics;
using System.Text.Json.Nodes;
using ImGuiNET;
using Laniakea.Configs;
using Laniakea.Model;
using Laniakea.Persistence;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>C3: a rebind is one synthetic "&lt;member&gt;.hotkey" SettingChange and is saved.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class HotkeyChangeTests : IDisposable
{
    private sealed class Settings
    {
        [Section("Actions")]
        [Button("Save", Hotkey = Key.F5)]
        public void Save() { }
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-hotkey-{Guid.NewGuid():N}");

    public HotkeyChangeTests()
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
        Title = "hotkey-" + Guid.NewGuid().ToString("N"),
        ConfigsFolder = Path.Combine(_folder, "configs"),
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

    private static Vector2 ButtonCenter()
    {
        var t = Themes.Dark;
        var window = new Vector2((1920f - t.WindowWidth) * 0.5f, (1080f - t.WindowHeight) * 0.5f);
        var cardX = window.X + t.SidebarWidth + t.WorkspacePaddingX;
        var cardY = window.Y + t.TopBarHeight + t.WorkspacePaddingTop;
        return new(cardX + t.CardPaddingX + (t.LeftColumnWidth - t.CardPaddingX * 2f) * 0.5f,
            cardY + t.CardHeaderHeight + t.RowHeight * 0.5f);
    }

    [Fact]
    public void A_rebind_reports_one_hotkey_change_saves_it_and_reloads_it()
    {
        var options = Options;
        var settings = new Settings();
        var app = LaniakeaMenu.Create(settings, options);
        var row = app.Setup.Model.AllRows.Single(row => row.Hotkey is not null);
        Assert.Equal(Key.F5, row.Hotkey!.Key);

        var changes = new List<SettingChange>();
        app.Changed += changes.Add;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);

        row.Hotkey.Key = Key.G; // what the chip writes after capture
        Click(frame, ButtonCenter()); // report it through the real user-edit path

        var change = Assert.Single(changes);
        Assert.Equal(("Save.hotkey", ChangeReason.User), (change.Name, change.Reason));
        Assert.Equal((Key.F5, Key.G), ((Key)change.OldValue!, (Key)change.NewValue!));
        Assert.Equal(1, app.Version); // the button changes no setting, so only the rebind counts
        app.Dispose();

        var saved = JsonNode.Parse(File.ReadAllText(options.SettingsFile!))!["settings"]!.AsObject();
        Assert.Equal("G", saved["Save.hotkey"]!.GetValue<string>());

        var model = MenuModel.Build(new Settings());
        new SettingsFile(model, options.SettingsFile!, () => new Settings()).Load();
        Assert.Equal(Key.G, model.AllRows.Single(r => r.Hotkey is not null).Hotkey!.Key);

        var loaded = new Settings();
        var loadedModel = MenuModel.Build(loaded);
        new SettingsFile(loadedModel, options.SettingsFile!, () => new Settings()).Load();
        Assert.Null(new ConfigStore(() => loadedModel.AllRows, options.ConfigsFolder, null).Save("keys"));
        Assert.Contains("\"Save.hotkey\": \"G\"", File.ReadAllText(Path.Combine(options.ConfigsFolder, "keys.json")));
    }
}
