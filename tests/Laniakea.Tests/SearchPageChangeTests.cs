using System.Numerics;
using ImGuiNET;
using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>Search follows pages added and removed through the real PageList/menu-thread path.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class SearchPageChangeTests : IDisposable
{
    private sealed class BasePage
    {
        [Page("Base")]
        [Toggle] public bool On;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-search-{Guid.NewGuid():N}");

    public SearchPageChangeTests()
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
        Title = "search-" + Guid.NewGuid().ToString("N"),
        ConfigsFolder = Path.Combine(_folder, "configs"),
        AutoSave = true, SettingsFile = Path.Combine(_folder, "settings.json"),
        ThemesFolder = Path.Combine(_folder, "themes"),
    };

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    [Fact]
    public void A_page_added_and_removed_at_runtime_changes_search()
    {
        var app = LaniakeaMenu.Create(new BasePage(), Options());
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        var index = new SearchIndex(app.Setup.Model);

        app.Pages.Add("Playground", _ => { });
        Assert.DoesNotContain(index.Find("playground"), result => result.Row is null); // queued for the menu thread
        Frame(frame);
        Assert.Contains(index.Find("playground"), result => result.Row is null && result.Page.Name == "Playground");

        app.Pages.Remove("Playground");
        Frame(frame);
        Assert.DoesNotContain(index.Find("playground"), result => result.Row is null);

        app.Dispose();
    }

    [Fact]
    public void A_runtime_page_that_only_differs_in_case_from_an_attribute_page_is_refused()
    {
        var app = LaniakeaMenu.Create(new BasePage(), Options());

        var error = Assert.Throws<ArgumentException>(() => app.Pages.Add("base", _ => { }));

        Assert.Contains("There is already a page called \"base\"", error.Message);
        app.Dispose();
    }
}
