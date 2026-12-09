using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Laniakea.Model;

namespace Laniakea.Persistence;

/// <summary>
/// Saves the settings object to a JSON file when it changes (debounced),
/// loads it at start-up, and resets it to the class's defaults.
/// <code>
/// { "version": 1, "settings": { "Enabled": true, "Fov": 42, ... }, "menu": { "Accent": ..., ... },
///   "window": { "width": 900, "height": 620 } }
/// </code>
/// "settings" holds the developer's class, "menu" Laniakea UI's own pages (theme,
/// last config), "window" the size the user dragged the menu to. Members are keyed by name; a missing or unreadable entry keeps its default.
/// </summary>
internal sealed partial class SettingsFile(MenuModel model, string? path, Func<object>? createDefaults, ChangeTracker? changes = null,
    BackgroundWriter? writer = null)
{
    private readonly BackgroundWriter _writer = writer ?? new BackgroundWriter();

    /// <summary>How long closing waits for a save that is still being written.</summary>
    public static readonly TimeSpan CloseWait = TimeSpan.FromSeconds(2);

    /// <summary>Changes are written this long after the last one.</summary>
    public const long DebounceMilliseconds = 500;

    /// <summary>A save that failed (file locked, disk full) is tried again this long after.</summary>
    public const long RetryMilliseconds = 2000;

    private long? _changedAt;

    /// <summary>Where the file lives, or null when auto-save is off.</summary>
    public string? Path { get; } = path;

    /// <summary>The <c>values</c> section: every <see cref="Saved{T}"/>.</summary>
    public SavedValues Values { get; } = new();

    /// <summary>The app's panels; their places are saved in <see cref="Values"/>.</summary>
    public PanelList Panels => _panels ??= new PanelList(Values);

    private PanelList? _panels;

    public bool AutoSave => Path is not null;

    /// <summary>The developer's <see cref="LaniakeaOptions.SettingsVersion"/>, written as "version".</summary>
    public int Version { get; init; } = 1;

    /// <summary><see cref="LaniakeaOptions.OnMigrate"/>: turns a file from an older version into the current shape.</summary>
    public Func<JsonObject, int, JsonObject>? Migrate { get; init; }

    /// <summary>False when the settings class has no parameterless constructor to take defaults from.</summary>
    public bool CanReset => createDefaults is not null;

    /// <summary>The last save problem, shown in the footer's tooltip. Cleared by the next good save.</summary>
    public string? Problem => _problem ?? _writer.Problem;

    private string? _problem;

    /// <summary>
    /// Set when the file couldn't be read at start-up. It was kept under
    /// <see cref="BrokenCopy"/> instead of being overwritten; shown in the footer.
    /// </summary>
    public string? LoadProblem { get; private set; }

    /// <summary>Where the unreadable file was moved, or null.</summary>
    public string? BrokenCopy { get; private set; }

    /// <summary>The menu's size after the user resized it (at 100 % scale), or null for the theme's size.</summary>
    public Vector2? WindowSize { get; set; }

    /// <summary>Where the user dragged the menu (screen pixels, before scaling), or null for the centre.</summary>
    public Vector2? WindowPosition { get; set; }

    private IEnumerable<Row> Rows(string store) => model.AllRows.Where(row => row.Store == store);

    /// <summary>The developer's settings (what configs and Reset work on).</summary>
    public IEnumerable<Row> UserRows => Rows(Model.Rows.UserStore);

    /// <summary>A setting changed: save soon.</summary>
    public void MarkChanged(long now) => _changedAt = now;

    /// <summary>
    /// Call every frame: once no change has come in for
    /// <see cref="DebounceMilliseconds"/>, the settings are turned into text
    /// here (so they belong together) and written on a background thread.
    /// A write that fails is tried again after <see cref="RetryMilliseconds"/>.
    /// </summary>
    public void Tick(long now)
    {
        if (_writer.TakeFailure() is not null && _changedAt is null)
            _changedAt = _queuedAt + RetryMilliseconds - DebounceMilliseconds;
        if (_changedAt is not { } at || now - at < DebounceMilliseconds) return;
        _changedAt = null;
        _queuedAt = now;
        if (Path is not null) _writer.Queue(Path, Text());
    }

    private long _queuedAt;

    /// <summary>Waits for background writes to finish (for tests and close).</summary>
    internal bool WaitForWrites() => _writer.Flush(CloseWait);

    /// <summary>On close: waits for a write in progress, then saves anything still waiting, on this thread.</summary>
    public void Flush()
    {
        _writer.Flush(CloseWait);
        if (_changedAt is not null || _writer.TakeFailure() is not null) Save();
    }

    /// <summary>
    /// Writes the file now, in the same worker queue as background saves, so
    /// older text can never land after it. False if it couldn't be written in
    /// time (see <see cref="Problem"/>); a timed-out write stays queued.
    /// </summary>
    public bool Save()
    {
        _changedAt = null;
        if (Path is null) return true;

        try
        {
            if (_writer.Write(Path, Text(), CloseWait))
            {
                _problem = null;
                return true;
            }

            _problem = _writer.Problem
                ?? $"Couldn't save {System.IO.Path.GetFileName(Path)}: the previous save is still being written.";
            return false;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _problem = $"Couldn't save {System.IO.Path.GetFileName(Path)}: {error.Message}";
            return false;
        }
    }

    // The whole file as text.
    private string Text()
    {
        var document = new JsonObject { ["version"] = Version };
        foreach (var store in Stores)
            if (store == Model.Rows.UserStore || Rows(store).Any(row => row.Saved))
                document[store] = SettingsJson.Write(Rows(store));
        if (Values.Count > 0) document["values"] = Values.Write();
        var window = new JsonObject();
        if (WindowSize is { } size)
        {
            window["width"] = MathF.Round(size.X);
            window["height"] = MathF.Round(size.Y);
        }

        if (WindowPosition is { } position)
        {
            window["x"] = MathF.Round(position.X);
            window["y"] = MathF.Round(position.Y);
        }

        if (window.Count > 0) document["window"] = window;

        return document.ToJsonString(Indented);
    }

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <summary>Puts every setting back to what a new settings object has.</summary>
    public void Reset(long now)
    {
        if (createDefaults is null) return;

        var defaults = createDefaults();
        foreach (var row in UserRows.Where(row => row.Saved))
            row.Control.Load(row.Member!, row.Control.Save(row.Member!.For(defaults)));
        foreach (var row in UserRows.Where(row => row.Hotkey is not null))
            row.Hotkey!.Key = row.Hotkey.Default;
        changes?.CheckAndSettle(ChangeReason.Reset);
        MarkChanged(now);
    }
}
