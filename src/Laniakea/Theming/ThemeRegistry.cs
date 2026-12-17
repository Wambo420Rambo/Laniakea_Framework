namespace Laniakea.Theming;

/// <summary>
/// Every theme the Theme page can pick: Laniakea UI's presets (made from the app's
/// own theme), the developer's (<see cref="LaniakeaOptions.ExtraThemes"/>), and
/// <c>*.json</c> files in the themes folder, read again when they change.
/// A file that can't be used is reported once and skipped; nothing here throws.
/// </summary>
internal sealed class ThemeRegistry
{
    private const long CheckEvery = 1000;

    private Theme _app;
    private readonly IReadOnlyDictionary<string, Theme> _extra;
    private readonly Action<string> _report;
    private readonly Func<string, FileInfo[]> _listFiles;
    private Dictionary<string, Theme> _themes = new(StringComparer.OrdinalIgnoreCase);
    private List<string> _names = [];
    private List<(string File, string Text)> _sources = [];
    private string _stamp = "";
    private bool _retryRead;
    private long _checkedAt = long.MinValue / 2; // far in the past, without overflowing now - _checkedAt

    public ThemeRegistry(Theme app, IReadOnlyDictionary<string, Theme>? extra, string? folder, Action<string> report,
        Func<string, FileInfo[]>? listFiles = null)
    {
        _app = app;
        _extra = extra ?? new Dictionary<string, Theme>();
        Folder = folder;
        _report = report;
        _listFiles = listFiles ?? (static path => new DirectoryInfo(path).GetFiles("*.json"));
        Reload();
    }

    /// <summary>The user themes folder, or null when theme files are off.</summary>
    public string? Folder { get; }

    /// <summary>Bumped whenever the list or a theme changed (so the page re-applies).</summary>
    public int Version { get; private set; }

    public IReadOnlyList<string> Names => _names;

    public Theme? Get(string? name) => name is not null && _themes.TryGetValue(name, out var theme) ? theme : null;

    /// <summary>Call every frame: looks at the folder once a second and reloads when a file was added, removed or saved.</summary>
    public void Tick(long now)
    {
        if (Folder is null || now - _checkedAt < CheckEvery) return;
        _checkedAt = now;
        if (_retryRead || Stamp() != _stamp) Reload();
    }

    /// <summary>A new theme of the app's own: "Default", and what the presets and parentless theme files build on.</summary>
    public void SetApp(Theme app)
    {
        _app = app;
        // Rebase the last file snapshot without waiting for the current contents
        // of any file. Tick still picks up changes when the files are readable.
        PublishThemes();
    }

    public void Reload()
    {
        _retryRead = false;
        var stamp = Stamp();
        var sources = ReadSources();
        // Keep the last complete file set while an editor is writing. At
        // startup, still publish the available files and retry the rest.
        if (_retryRead && Version > 0) return;
        _stamp = stamp;
        _sources = sources;
        PublishThemes();
    }

    private void PublishThemes()
    {
        var themes = new Dictionary<string, Theme>(StringComparer.OrdinalIgnoreCase) { ["Default"] = _app };
        foreach (var preset in Enum.GetValues<ThemePreset>().Where(p => p != ThemePreset.Default))
            themes[preset.ToString()] = ThemeLook.Preset(_app, preset);
        foreach (var (name, theme) in _extra) themes[name] = theme;
        var names = themes.Keys.ToList();
        names.AddRange(ApplySources(themes));
        _themes = themes;
        _names = names;
        Version++;
    }

    private List<(string File, string Text)> ReadSources()
    {
        List<(string File, string Text)> sources = [];
        foreach (var entry in (ListFiles() ?? []).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
        {
            var file = entry.FullName;
            string text;
            try
            {
                if (new FileInfo(file).Length > Persistence.FileLimits.ThemeBytes)
                {
                    _report($"{Path.GetFileName(file)} is larger than {Persistence.FileLimits.ThemeBytes / 1024} KB, so it isn't read as a theme");
                    continue;
                }

                text = Persistence.FileLimits.ReadText(file, Persistence.FileLimits.ThemeBytes, "theme");
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                _retryRead = true;
                continue;
            }

            sources.Add((file, text));
        }
        return sources;
    }

    // Files can name each other as parents, in any order: keep resolving until nothing more can be.
    private IEnumerable<string> ApplySources(Dictionary<string, Theme> themes)
    {
        var pending = new List<(string File, string Text, ThemeJson.Header Header, System.Text.Json.Nodes.JsonObject Json)>();
        foreach (var (file, text) in _sources)
        {
            var header = ThemeJson.ReadHeader(text, Path.GetFileNameWithoutExtension(file), out var json, out var problem);
            if (header is null) _report($"{Path.GetFileName(file)} {problem}");
            else pending.Add((file, text, header, json!));
        }

        bool progress;
        do
        {
            progress = false;
            foreach (var entry in pending.ToList())
            {
                if (entry.Header.Parent is { } parentName && !themes.ContainsKey(parentName)
                    && pending.Any(other => other.Header.Name.Equals(parentName, StringComparison.OrdinalIgnoreCase))) continue;
                var parent = entry.Header.Parent is null ? _app : themes.GetValueOrDefault(entry.Header.Parent);
                var problems = new List<string>();
                if (parent is null) problems.Add($"its parent \"{entry.Header.Parent}\" doesn't exist, so it is based on Default");
                var theme = ThemeJson.Apply(parent ?? _app, entry.Json, entry.Text, problems);
                foreach (var problem in problems) _report($"{Path.GetFileName(entry.File)}: {problem}");
                pending.Remove(entry);
                progress = true;
                if (theme is null) continue; // a bad size rejects the file; the theme that is showing stays
                if (themes.ContainsKey(entry.Header.Name) && !_extra.ContainsKey(entry.Header.Name) && Enum.TryParse<ThemePreset>(entry.Header.Name, true, out _))
                {
                    _report($"{Path.GetFileName(entry.File)}: \"{entry.Header.Name}\" is a built-in theme's name, so the file was skipped");
                    continue;
                }

                var isNew = !themes.ContainsKey(entry.Header.Name);
                themes[entry.Header.Name] = theme;
                if (isNew) yield return entry.Header.Name;
            }
        }
        while (progress && pending.Count > 0);

        foreach (var entry in pending) // parents that only name each other
            _report($"{Path.GetFileName(entry.File)}: its parent \"{entry.Header.Parent}\" leads back to itself, so it was skipped");
    }

    private FileInfo[]? ListFiles()
    {
        if (Folder is null) return [];
        try { return _listFiles(Folder); }
        catch (Exception error) when (error is DirectoryNotFoundException or FileNotFoundException)
        {
            return []; // a missing folder really is empty
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Directory.Exists would report false here as well. Keep the last
            // good set until we can tell whether the folder actually changed.
            _retryRead = true;
            return null;
        }
    }

    // Every file's name, size and time: any change means reload.
    private string Stamp()
    {
        if (ListFiles() is not { } files) return _stamp;
        try
        {
            return string.Join("|", files.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                .Select(f => $"{f.Name}:{f.Length}:{f.LastWriteTimeUtc.Ticks}"));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _retryRead = true;
            return _stamp;
        }
    }
}
