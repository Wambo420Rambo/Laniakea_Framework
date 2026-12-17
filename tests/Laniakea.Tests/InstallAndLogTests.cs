using System.Diagnostics;
using System.Numerics;
using System.Text.Json.Nodes;
using ImGuiNET;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>The panic key default, the log, and the package template.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class InstallAndLogTests : IDisposable
{
    private sealed class Sample
    {
        [Toggle] public bool On;
    }

    private static readonly string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-log-{Guid.NewGuid():N}");
    private readonly IntPtr _context;

    public InstallAndLogTests()
    {
        Directory.CreateDirectory(_folder);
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
    public void There_is_no_panic_key_by_default_and_never_Delete()
    {
        Assert.Equal(Key.None, new LaniakeaOptions().PanicKey);
        Assert.Contains("deletes text", Assert.Throws<InvalidOperationException>(() => new LaniakeaOptions { PanicKey = Key.Delete }.Validate()).Message);
        Assert.Throws<InvalidOperationException>(() => new LaniakeaOptions { PanicKey = Key.Backspace }.Validate());
        new LaniakeaOptions { PanicKey = Key.F12 }.Validate();
    }

    // The log file stops growing at its limit; the older lines move to "<name>.1".
    [Fact]
    public void The_log_file_rolls_over_at_its_size_limit()
    {
        var file = Path.Combine(_folder, "app.log");
        var log = new LaniakeaLog(100, file) { MaxFileBytes = 200 };
        for (var i = 0; i < 40; i++) log.Info($"line {i:00} " + new string('x', 20));
        Assert.True(log.Flush(TimeSpan.FromSeconds(10)));

        Assert.True(new FileInfo(file).Length < 200 + 64, "the log file went past its limit");
        Assert.True(File.Exists(file + ".1"));
        Assert.Contains("line 39", File.ReadAllText(file));
    }

    // A Written handler that throws doesn't break the code that logs.
    [Fact]
    public void A_throwing_log_handler_does_not_break_logging()
    {
        var log = new LaniakeaLog(100, null);
        log.Written += _ => throw new InvalidOperationException("handler");

        log.Info("one");
        log.Warn("two");

        Assert.Equal(2, log.Entries.Count);
    }

    [Fact]
    public void The_log_keeps_the_last_lines_writes_the_file_and_shows_a_page()
    {
        var file = Path.Combine(_folder, "app.log");
        var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = "log-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
            LogSize = 10,
            LogPage = true,
            LogFile = file,
        });
        var heard = new List<LogLevel>();
        app.Log.Written += _ => throw new InvalidOperationException("Bad listener");
        app.Log.Written += entry => heard.Add(entry.Level);
        for (var i = 0; i < 12; i++) app.Log.Info($"line {i}");
        app.Log.Warn("careful");
        app.Log.Error("failed", new InvalidOperationException("boom"));

        var entries = app.Log.Entries;
        Assert.Equal(10, entries.Count);
        Assert.Equal("line 4", entries[0].Text);
        Assert.Equal("failed: InvalidOperationException: boom", entries[^1].Text);
        Assert.Contains("  ERROR  failed", entries[^1].Line);
        Assert.Equal(14, heard.Count);
        Assert.Contains(LaniakeaLogPageName(), app.Pages.Names);

        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        app.ShowPage("Log");
        for (var i = 0; i < 3; i++)
        {
            ImGui.NewFrame();
            frame.Draw();
            ImGui.Render();
        }

        app.Log.Clear();
        Assert.Empty(app.Log.Entries);
        app.Dispose();
        Assert.True(typeof(LaniakeaLog).GetMethod("Flush", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .Invoke(app.Log, [TimeSpan.FromSeconds(5)]) is true);
        var lines = File.ReadAllLines(file);
        Assert.Equal(15, lines.Length); // the file keeps everything, in order, and the error's details under its line
        Assert.Equal("System.InvalidOperationException: boom", lines[14]);
        Assert.EndsWith("line 0", lines[0]);
        Assert.Contains("WARN   careful", lines[12]);
    }

    // A LogFile or SettingsFile under a sub-folder that doesn't exist yet is created, not silently dropped.
    [Fact]
    public void A_log_or_settings_file_in_a_missing_subfolder_is_created()
    {
        // The settings writer makes the parent folder first.
        var settings = Path.Combine(_folder, "profiles", "settings.json");
        Laniakea.Persistence.BackgroundWriter.WriteFile(settings, "{}");
        Assert.True(File.Exists(settings));

        // The log writer does too; before the fix the IOException was swallowed and nothing was written.
        var log = Path.Combine(_folder, "logs", "app.log");
        var app = LaniakeaMenu.Create(new Sample(), new LaniakeaOptions
        {
            Title = "log-" + Guid.NewGuid().ToString("N"),
            ConfigsFolder = _folder,
            AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
            LogFile = log,
        });
        app.Log.Info("hello from a sub-folder");
        Assert.True(typeof(LaniakeaLog).GetMethod("Flush", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .Invoke(app.Log, [TimeSpan.FromSeconds(5)]) is true);
        app.Dispose();
        Assert.True(File.Exists(log));
    }

    private static string LaniakeaLogPageName() => Laniakea.Builtin.LogPage.Name;

    [Fact]
    public void The_template_is_a_valid_dotnet_new_template_for_the_current_package()
    {
        var template = Path.Combine(Root, "templates", "Laniakea.Templates", "content", "laniakea");
        var config = JsonNode.Parse(File.ReadAllText(Path.Combine(template, ".template.config", "template.json")))!;
        Assert.Equal("laniakea", config["shortName"]!.GetValue<string>());
        Assert.Equal("TemplateApp", config["sourceName"]!.GetValue<string>());
        var version = System.Xml.Linq.XDocument.Load(Path.Combine(Root, "Directory.Build.props")).Descendants("LaniakeaVersion").Single().Value;
        Assert.Equal(version, config["symbols"]!["LaniakeaVersion"]!["defaultValue"]!.GetValue<string>());
        Assert.True(File.Exists(Path.Combine(template, "Program.cs")));
        Assert.Contains("Panels.Add", File.ReadAllText(Path.Combine(template, "Program.cs")));
    }

    // Packs Laniakea UI and the template, creates a project with dotnet new laniakea and builds it.
    // Slow (about a minute), so it runs when LANIAKEA_TEMPLATE_TEST=1 (set it in CI).
    [Fact]
    public void A_project_made_with_dotnet_new_laniakea_builds()
    {
        if (Environment.GetEnvironmentVariable("LANIAKEA_TEMPLATE_TEST") != "1") return;
        var run = Process.Start(new ProcessStartInfo("bash", $"\"{Path.Combine(Root, "tests", "template-check.sh")}\"")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        var output = run.StandardOutput.ReadToEnd() + run.StandardError.ReadToEnd();
        run.WaitForExit();
        Assert.True(run.ExitCode == 0, output);
    }
}
