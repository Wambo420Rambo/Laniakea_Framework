using System.Numerics;
using ImGuiNET;
using Laniakea.Lists;
using Laniakea.Rendering;

namespace Laniakea.Tests;

// A list item's own rows go through the normal row renderer and stay wired.
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class ListRowTests : IDisposable
{
    public sealed class Entry
    {
        [Text] public string Name = "point";
        [Toggle(Hotkey = Key.F24)] public bool Enabled;
        [Slider(0, 100, OnChange = nameof(ValueChanged))] public float Value;
        [Keybind] public Bind Trigger = new(Key.F24, BindMode.Hold);

        public int Changes;

        public void ValueChanged() => Changes++;
    }

    private sealed class Settings
    {
        [ListOf(typeof(Entry))] public List<Entry> Items = [new(), new()];
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-listrows-{Guid.NewGuid():N}");

    public ListRowTests()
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

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    [Fact]
    public void Item_rows_track_the_bind_hotkey_and_OnChange_paths()
    {
        var settings = new Settings();
        var app = LaniakeaMenu.Create(settings, new LaniakeaOptions
        {
            Title = "listrows-" + Guid.NewGuid().ToString("N"),
            ConfigsPage = false,
            ThemePage = false,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
        });
        var changes = new List<SettingChange>();
        app.Changed += changes.Add;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        Frame(frame);

        var list = Assert.IsType<ListControl<Entry>>(
            app.Setup.Model.AllRows.Select(row => row.Control).OfType<ListControl<Entry>>().Single());
        list.OpenAll();
        Frame(frame);
        Frame(frame);
        var rows = list.ItemRows;
        Assert.NotEmpty(rows);
        Assert.Contains(rows, row => row.Control is BindControl);
        Assert.Contains(rows, row => row.Hotkey is not null);

        // A bind inside a list is ticked like any other: the menu sets its owner and pauses it while typing.
        Assert.Same(app.Setup.Context, settings.Items[0].Trigger.Owner);

        // Changing a list item's own setting reports OnChange and Changed.
        app.Set(s => s.Items[0].Value = 42f);
        Frame(frame);
        Frame(frame);
        Assert.Equal(1, settings.Items[0].Changes);
        Assert.Contains(changes, change => change.Name == nameof(Entry.Value) && change.Reason == ChangeReason.Code);

        // Rebind the item's hotkey: the change tracker watches it (the chip writes the key, the check reports it).
        var hotkey = rows.First(row => row.Hotkey is not null).Hotkey!;
        hotkey.Key = Key.G;
        app.Setup.Changes.Check(ChangeReason.User);
        Assert.Contains(changes, change => change.Name == nameof(Entry.Enabled) + ".hotkey");
        app.Dispose();
    }
}
