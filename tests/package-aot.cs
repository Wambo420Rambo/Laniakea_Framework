using Laniakea;
using System.Runtime.CompilerServices;

// Copied into the temporary template only for local Native AOT qualification.
internal static class PackageAot
{
    internal sealed record Entry(string Name, int? Count);

    internal sealed class Probe
    {
        [Toggle] public bool Enabled;
        [Saved] public Queue<Entry> History = new();
    }

    internal sealed record WireEntry(string Name);

    internal sealed class Profile
    {
        public string Name = "before";
        [NotShared] public string Local = "private-path";
    }

    internal sealed class WireSettings
    {
        [Toggle] public bool Enabled;
        [Saved] public IReadOnlyList<WireEntry> Recent = new List<WireEntry> { new("before") };
        [Saved] public List<Profile> Profiles = [new()];
    }

    internal static LaniakeaApp<WireSettings> CreateBridgeMenu()
    {
        if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Expected Native AOT.");
        var menu = LaniakeaMenu.Create(new WireSettings(), new LaniakeaOptions
        {
            Title = "AOT bridge check", AutoSave = false, SingleInstance = false,
            DataDirectory = AppContext.BaseDirectory, ErrorDialog = ErrorDialog.Never,
        });
        menu.Changed += change =>
        {
            if (change.Name != nameof(WireSettings.Enabled)) return;
            menu.Set(settings =>
            {
                settings.Recent = new WireEntry[] { new("after") };
                settings.Profiles[0].Name = "after";
            });
        };
        return menu;
    }

    internal static int Run(bool read)
    {
        try
        {
            if (RuntimeFeature.IsDynamicCodeSupported)
                throw new InvalidOperationException("The restart probe requires Native AOT.");

            var settings = new Probe();
            using var menu = LaniakeaMenu.Create(settings, new LaniakeaOptions
            {
                Title = "AOT persistence check",
                SingleInstance = false,
                DataDirectory = AppContext.BaseDirectory,
                SettingsFile = "aot-restart.json",
                AutoSave = true,
                ErrorDialog = ErrorDialog.Never,
            });
            var recent = menu.Saved("recent", new Dictionary<string, Queue<Entry>>());
            var expected = new[] { new Entry("first", null), new Entry("second", 17) };
            var verified = false;
            menu.Loaded += () =>
            {
                if (read)
                {
                    verified = settings.Enabled && settings.History.SequenceEqual(expected)
                        && recent.Value.TryGetValue("page", out var history)
                        && history.SequenceEqual(expected);
                    return;
                }

                settings.Enabled = true;
                settings.History = new Queue<Entry>(expected);
                recent.Value = new Dictionary<string, Queue<Entry>> { ["page"] = new(expected) };
                verified = true;
            };

            var result = PackageFrame.Run(menu);
            if (result != 0) return result;
            if (!verified) throw new InvalidOperationException("The AOT settings or saved key did not survive restart.");
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText("frame-error.txt", error.ToString());
            return 3;
        }
    }
}
