using System.Numerics;
using ImGuiNET;
using Laniakea.Customization.Astra;
using Laniakea.Customization.Wayfinder;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>Every page of the two Customization menus on real ImGui frames: nothing throws while drawing, and Wayfinder's controls react.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class CustomizationSampleFrameTests : IDisposable
{
    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-customization-{Guid.NewGuid():N}");

    public CustomizationSampleFrameTests()
    {
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        var io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1920, 1080);
        io.DeltaTime = 1f / 60f;
        unsafe { io.NativePtr->IniFilename = null; }
    }

    public void Dispose()
    {
        ImGui.DestroyContext(_context);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [Fact]
    public void Astra_draws_every_page_with_every_artwork()
    {
        using var menu = AstraMenu.Create(_folder);
        DrawEveryPage(menu, Enum.GetValues<SidebarArtwork>().Select(artwork => (Action<AstraSettings>)(s => s.Appearance.Artwork = artwork)));
    }

    [Fact]
    public void Wayfinder_draws_every_page_with_every_profile()
    {
        using var menu = WayfinderMenu.Create(_folder);
        DrawEveryPage(menu, Profile.All.Select(profile => profile.Apply));
    }

    [Fact]
    public void The_menu_opens_on_a_page_inserted_first_and_a_big_index_stays_before_the_built_in_pages()
    {
        using var menu = LaniakeaMenu.Create(new WayfinderSettings(), new LaniakeaOptions { DataDirectory = _folder, ThemePage = true });
        var first = 0;
        menu.Pages.Insert(0, "First", _ => first++);
        menu.Pages.Insert(99, "Last", _ => { });
        Assert.Throws<ArgumentOutOfRangeException>(() => menu.Pages.Insert(-1, "Never", _ => { }));
        Assert.Equal(["First", "Gameplay", "World & HUD", "Controls", "Last", "Theme"], menu.Pages.Names);

        var frame = menu.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Draw(frame);
        Assert.True(first > 0);
    }

    [Fact]
    public void Wayfinders_own_controls_react_to_clicks_on_both_kinds_of_page()
    {
        using var menu = WayfinderMenu.Create(_folder);
        var (frame, down) = Start(menu);

        Click(frame, new Vector2(700, 652)); // Overview (hand-drawn): Show world compass
        Assert.False(menu.Settings.World.ShowCompass);
        Assert.False(menu.Panels["Compass"]!.Visible);

        Click(frame, new Vector2(118, 201)); // the sidebar's second row
        Click(frame, HoldInteraction); // Gameplay (attributes): Hold interaction
        Assert.False(menu.Settings.Gameplay.HoldInteraction);

        menu.ShowPage("Controls");
        Click(frame, new Vector2(703, 156)); // the key of Open map
        down.Add(Key.T);
        Draw(frame);
        down.Clear();
        Draw(frame);
        Assert.Equal(Key.T, menu.Settings.Controls.OpenMap.Key);

        Click(frame, new Vector2(703, 156));
        down.Add(Key.Escape);
        Draw(frame);
        Assert.Equal(Key.T, menu.Settings.Controls.OpenMap.Key);
    }

    [Fact]
    public void Wayfinders_Cancel_goes_back_to_the_last_applied_settings()
    {
        using var menu = WayfinderMenu.Create(_folder);
        var (frame, _) = Start(menu);
        menu.ShowPage("Gameplay");
        Draw(frame);

        Click(frame, HoldInteraction);
        Assert.False(menu.Settings.Gameplay.HoldInteraction); // a change works at once
        Click(frame, Cancel);
        Assert.True(menu.Settings.Gameplay.HoldInteraction);

        Click(frame, HoldInteraction);
        Click(frame, Apply);
        Click(frame, HoldInteraction);
        Assert.True(menu.Settings.Gameplay.HoldInteraction);
        Click(frame, Cancel);
        Assert.False(menu.Settings.Gameplay.HoldInteraction);
    }

    // Places in Wayfinder's window, counted from its corner.
    private static readonly Vector2 HoldInteraction = new(698, 205);
    private static readonly Vector2 Apply = new(1063, 703);
    private static readonly Vector2 Cancel = new(1202, 703);

    private static (LaniakeaFrame Frame, HashSet<Key> Down) Start<T>(LaniakeaApp<T> menu) where T : class
    {
        var frame = menu.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        var down = new HashSet<Key>();
        menu.Setup.Context.IsKeyDown = down.Contains; // a fake keyboard
        Draw(frame);
        Draw(frame);
        return (frame, down);
    }

    // `at` counts from the window's corner: Wayfinder's 1280 x 740 in the middle of 1920 x 1080.
    private static void Click(LaniakeaFrame frame, Vector2 at)
    {
        var io = ImGui.GetIO();
        io.AddMousePosEvent(at.X + 320, at.Y + 170);
        Draw(frame);
        io.AddMouseButtonEvent(0, true);
        Draw(frame);
        io.AddMouseButtonEvent(0, false);
        Draw(frame);
        Draw(frame);
    }

    private static void DrawEveryPage<T>(LaniakeaApp<T> menu, IEnumerable<Action<T>> states) where T : class
    {
        var errors = new List<LaniakeaError>();
        menu.ErrorReported += errors.Add;
        var frame = menu.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        foreach (var state in states)
        {
            menu.Set(state);
            foreach (var page in menu.Pages.Names)
            {
                menu.ShowPage(page);
                Draw(frame);
                Draw(frame);
            }
        }
        Assert.Empty(errors);
        Assert.True(ImGui.GetDrawData().TotalVtxCount > 0);
    }

    private static void Draw(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }
}
