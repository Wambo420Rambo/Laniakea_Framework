using System.Numerics;
using ImGuiNET;
using Laniakea.Persistence;

namespace Laniakea.Tests;

/// <summary>Files larger than their limit are refused instead of being read.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class FileLimitsTests : IDisposable
{
    [Fact]
    public void The_bounded_reader_keeps_BOM_detection_and_rejects_an_oversized_binary()
    {
        var path = Path.GetTempFileName();
        try
        {
            const string text = "Größe 茶";
            File.WriteAllText(path, text, System.Text.Encoding.Unicode);
            byte[] expected = File.ReadAllBytes(path);
            Assert.Equal(text, FileLimits.ReadText(path, expected.Length, "test"));
            Assert.Equal(expected, FileLimits.ReadBytes(path, expected.Length, "test"));
            Assert.Throws<FileLimits.TooLargeException>(() => FileLimits.ReadBytes(path, expected.Length - 1, "test"));
        }
        finally { File.Delete(path); }
    }

    private sealed class Sample
    {
        [Slider(0, 1000)] public float Fov = 90;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-limits-{Guid.NewGuid():N}");

    public FileLimitsTests()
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

    [Fact]
    public void A_settings_file_over_the_size_limit_is_not_read_and_kept_aside()
    {
        var path = Path.Combine(_folder, "s.json");
        using (var file = File.Create(path)) file.SetLength(FileLimits.SettingsBytes + 1);
        var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = "limits-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
            AutoSave = true, SettingsFile = path,
        });
        app.Attach(new FakeBackend());
        Assert.Contains("more than the", app.SettingsStore.LoadProblem);
        Assert.Equal(90f, app.Settings.Fov);
        Assert.False(File.Exists(path)); // moved aside, so the next save doesn't lose it
        app.Dispose();
    }

    [Fact]
    public void A_config_file_over_the_size_limit_is_refused()
    {
        var path = Path.Combine(_folder, "Huge.json");
        using (var file = File.Create(path)) file.SetLength(FileLimits.ConfigBytes + 1);
        var error = Assert.Throws<FileLimits.TooLargeException>(() => FileLimits.ReadText(path, FileLimits.ConfigBytes, "config"));
        Assert.Contains("Huge.json is", error.Message);
    }

    [Fact]
    public void A_sound_file_over_the_size_limit_is_refused_before_reading()
    {
        var path = Path.Combine(_folder, "Huge.ogg");
        using (var file = File.Create(path)) file.SetLength(FileLimits.SoundBytes + 1);
        var error = Assert.Throws<FileLimits.TooLargeException>(() => FileLimits.ReadBytes(path, FileLimits.SoundBytes, "sound"));
        Assert.Contains("Huge.ogg is", error.Message);
    }
}
