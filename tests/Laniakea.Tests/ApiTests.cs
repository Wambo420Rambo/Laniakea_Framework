using System.Numerics;
using ImGuiNET;
using Laniakea.Builtin;
using Laniakea.Configs;
using Laniakea.Model;
using Laniakea.Persistence;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>The developer API: change events, OnChange, Set, Snapshot, Bind.</summary>
public sealed class ApiTests : IDisposable
{
    private sealed class Sample
    {
        [Page("Main")]
        [Section("General")]
        [Slider(0, 180, OnChange = nameof(FovChanged))] public float Fov = 42;
        [Toggle(OnChange = nameof(Ping))] public bool Enabled;
        [Color] public Vector4 Tint = new(1, 0, 0, 1);
        [Keybind] public Bind AimKey = new(Key.Mouse5, BindMode.Hold);

        public readonly List<float> Seen = [];
        public int Pings;
        private void FovChanged(float fov) => Seen.Add(fov);
        public void Ping() => Pings++;
    }

    private sealed class BadCallback
    {
        [Page("Main")]
        [Section("General")]
        [Slider(0, 1, OnChange = "Missing")] public float Value;
    }

    private sealed class NoDefaultConstructor(int seed)
    {
        public int Seed { get; } = seed;
        [Toggle] public bool On;
    }

    private sealed class Cascade
    {
        [Toggle(OnChange = nameof(AChanged))] public bool A;
        [Toggle] public bool B;
        public int ACalls;

        private void AChanged(bool value)
        {
            ACalls++;
            B = value;
        }
    }

    private sealed class Cycle
    {
        [Toggle(OnChange = nameof(AChanged))] public bool A;
        [Toggle(OnChange = nameof(BChanged))] public bool B;
        public int Calls;

        private void AChanged(bool value)
        {
            Calls++;
            B = !B;
        }

        private void BChanged(bool value)
        {
            Calls++;
            A = !A;
        }
    }

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-api-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private LaniakeaOptions Options => new() { ConfigsFolder = _folder, AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json") };

    [Fact]
    public void Set_reports_the_change_calls_OnChange_and_keeps_sliders_in_range()
    {
        var settings = new Sample();
        var app = LaniakeaMenu.Create(settings, Options);
        var changes = new List<SettingChange>();
        app.Changed += changes.Add;

        app.Set(s => s.Fov = 9999);

        Assert.Equal(180, settings.Fov);
        var change = Assert.Single(changes);
        Assert.Equal(("Fov", 42f, 180f, ChangeReason.Code), (change.Name, (float)change.OldValue!, (float)change.NewValue!, change.Reason));
        Assert.Equal([180f], settings.Seen);
        Assert.Equal(1, app.Version);

        app.Set(s => s.Enabled = true);
        Assert.Equal(1, settings.Pings); // a no-parameter OnChange works too
        Assert.Equal(2, app.Version);
    }

    [Fact]
    public void Watch_sees_only_its_setting_with_the_typed_value_until_disposed()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options);
        var seen = new List<float>();
        var watch = app.Watch(s => s.Fov, seen.Add);

        app.Set(s => s.Fov = 60);
        app.Set(s => s.Enabled = true);
        watch.Dispose();
        app.Set(s => s.Fov = 70);

        Assert.Equal([60f], seen);
    }

    private class BaseWatchSettings
    {
        [Toggle, SavedAs("BaseEnabled")] public bool Enabled;
    }

    private sealed class DerivedWatchSettings : BaseWatchSettings
    {
        [Toggle, SavedAs("DerivedEnabled")] public new bool Enabled;
    }

    [Fact]
    public void Watch_distinguishes_hidden_members_with_the_same_name()
    {
        var app = LaniakeaMenu.Create(new DerivedWatchSettings(), Options);
        var derived = new List<bool>();
        var inherited = new List<bool>();
        using var watch = app.Watch(s => s.Enabled, derived.Add);
        using var watchBase = app.Watch(s => ((BaseWatchSettings)s).Enabled, inherited.Add);

        var handle = app.Setting(s => s.Enabled);
        var handleSeen = new List<bool>();
        using var viaHandle = handle.Watch(handleSeen.Add);
        app.Set(s => ((BaseWatchSettings)s).Enabled, true);
        Assert.Empty(derived);
        Assert.Equal([true], inherited);
        Assert.False(handle.Value);
        Assert.Empty(handleSeen);
        handle.Set(true);
        Assert.Equal([true], derived);
        Assert.Equal([true], inherited);
        Assert.Equal([true], handleSeen);
    }

    public interface IWatchAlias { bool On { get; set; } }
    public class AliasedBase : IWatchAlias
    {
        [Toggle] public virtual bool On { get; set; }
    }

    public sealed class AliasedDerived : AliasedBase
    {
        public override bool On { get; set; }
    }

    [Fact]
    public void Watch_accepts_interface_and_virtual_property_aliases()
    {
        var settings = new AliasedDerived();
        using var app = LaniakeaMenu.Create<IWatchAlias>(settings, Options);
        var byInterface = new List<bool>();
        var byOverride = new List<bool>();
        using var viaInterface = app.Watch(s => s.On, byInterface.Add);
        using var viaOverride = app.Watch(s => ((AliasedDerived)s).On, byOverride.Add);
        app.Set(s => s.On, true);
        Assert.True(app.Setting(s => ((AliasedDerived)s).On).Value);
        Assert.Equal([true], byInterface);
        Assert.Equal([true], byOverride);
    }

    public interface IReadWatch<out T> { T Text { get; } }

    public sealed class GeneratedCovariantSettings : IReadWatch<string>
    {
        [Text] public string Text { get; set; } = "";
    }

    private sealed class ReflectedCovariantSettings : IReadWatch<string>
    {
        [Text] public string Text { get; set; } = "";
    }

    public sealed class AmbiguousCovariantSettings : IReadWatch<string>, IReadWatch<Uri>
    {
        [Text] public string Text { get; set; } = "";
        Uri IReadWatch<Uri>.Text => new("https://example.com");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Watch_reconciles_a_unique_covariant_interface_selector(bool generated)
    {
        IReadWatch<string> settings = generated ? new GeneratedCovariantSettings() : new ReflectedCovariantSettings();
        Assert.Equal(generated, Shapes.IsGenerated(settings.GetType()));
        using var app = LaniakeaMenu.Create<IReadWatch<object>>(settings, Options);
        var seen = new List<object>();
        using var watch = app.Watch(s => s.Text, seen.Add);
        app.Set(s => SetText((IReadWatch<string>)s, "selected"));
        Assert.Equal(["selected"], seen);

        static void SetText(IReadWatch<string> target, string value)
        {
            if (target is GeneratedCovariantSettings generated) generated.Text = value;
            else ((ReflectedCovariantSettings)target).Text = value;
        }
    }

    [Fact]
    public void Watch_preserves_exact_aliases_and_rejects_ambiguous_covariant_views()
    {
        using var app = LaniakeaMenu.Create(new AmbiguousCovariantSettings(), Options);
        var seen = new List<string>();
        using var watch = app.Watch(s => ((IReadWatch<string>)s).Text, seen.Add);

        Assert.Throws<ArgumentException>(() => app.Watch(s => ((IReadWatch<object>)s).Text, _ => { }));
        app.Set(s => s.Text = "exact");
        Assert.Equal(["exact"], seen);
    }

    [Fact]
    public void Typed_conditions_target_only_the_selected_hidden_row()
    {
        using var app = LaniakeaMenu.Create(new DerivedWatchSettings(), Options);
        var rows = app.Setup.Model.RowsOf(nameof(DerivedWatchSettings.Enabled));
        var inherited = Assert.Single(rows, row => row.Member!.SavedName == "BaseEnabled");
        var derived = Assert.Single(rows, row => row.Member!.SavedName == "DerivedEnabled");

        app.ShowIf(s => s.Enabled, _ => false);
        Assert.True(inherited.Visible);
        Assert.False(derived.Visible);

        app.EnableIf(s => ((BaseWatchSettings)s).Enabled, _ => false);
        Assert.False(inherited.Enabled);
        Assert.Null(derived.EnableIf);
    }

    [Fact]
    public void Watch_rejects_what_isnt_a_setting()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options);
        Assert.Throws<ArgumentException>(() => app.Watch(s => s.Pings, _ => { }));
        Assert.Throws<ArgumentException>(() => app.Watch(s => s.Fov * 2, _ => { }));
        Assert.Throws<ArgumentException>(() => app.Watch<double>(s => s.Fov, _ => { }));
    }

    [Fact]
    public void Load_reset_and_configs_report_their_own_reason()
    {
        Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, "s.json");
        var saved = new Sample { Fov = 90 };
        new SettingsFile(MenuModel.Build(saved), path, null).Save();

        var settings = new Sample();
        var setup = MenuSetup.Build(settings, Options);
        var reasons = new List<(string, ChangeReason)>();
        setup.Changes.Changed += c => reasons.Add((c.Name, c.Reason));
        var file = new SettingsFile(setup.Model, path, setup.CreateDefaults, setup.Changes);

        file.Load();
        file.Reset(0);
        new ConfigStore(() => setup.Model.AllRows, _folder, setup.Changes)
            .Apply("{\"settings\":{\"Enabled\":true}}");

        Assert.Equal([("Fov", ChangeReason.Load), ("Fov", ChangeReason.Reset), ("Enabled", ChangeReason.Config)], reasons);
    }

    [Fact]
    public void A_snapshot_is_a_separate_copy_until_the_next_change()
    {
        var settings = new Sample();
        var app = LaniakeaMenu.Create(settings, Options);

        var first = app.Snapshot();
        Assert.NotSame(settings, first);
        Assert.NotSame(settings.AimKey, first.AimKey);
        Assert.Same(first, app.Snapshot()); // nothing changed

        app.Set(s => s.Tint = new Vector4(0, 1, 0, 1));
        var second = app.Snapshot();
        Assert.Equal(new Vector4(1, 0, 0, 1), first.Tint);
        Assert.Equal(new Vector4(0, 1, 0, 1), second.Tint);
    }

    [Fact]
    public void Snapshot_throws_clearly_without_a_public_parameterless_constructor()
    {
        var settings = new NoDefaultConstructor(7) { On = true };
        var app = LaniakeaMenu.Create(settings, Options);

        Assert.False(app.CanSnapshot);
        Assert.False(((ILaniakeaApp)app).CanSnapshot);
        var error = Assert.Throws<InvalidOperationException>(() => app.Snapshot());
        Assert.Contains("public parameterless constructor", error.Message);
        Assert.Throws<InvalidOperationException>(() => ((ILaniakeaApp)app).Snapshot());
    }

    [Fact]
    public void Snapshot_is_a_consistent_copy_when_the_class_can_be_constructed()
    {
        var settings = new Sample { Fov = 33, Enabled = true };
        var app = LaniakeaMenu.Create(settings, Options);

        Assert.True(app.CanSnapshot);
        var copy = app.Snapshot();
        Assert.NotSame(settings, copy);
        Assert.Equal((33f, true), (copy.Fov, copy.Enabled));
        var throughInterface = Assert.IsType<Sample>(((ILaniakeaApp)app).Snapshot());
        Assert.Equal((33f, true), (throughInterface.Fov, throughInterface.Enabled));
    }

    [Fact]
    public void Old_values_of_objects_are_copies()
    {
        var settings = new Sample();
        var app = LaniakeaMenu.Create(settings, Options);
        SettingChange? change = null;
        app.Changed += c => change = c;

        app.Set(s => s.AimKey.Mode = BindMode.Toggle); // edited in place
        Assert.Equal(BindMode.Hold, ((Bind)change!.OldValue!).Mode);
        Assert.Equal(BindMode.Toggle, ((Bind)change.NewValue!).Mode);
    }

    [Fact]
    public void An_OnChange_that_sets_another_setting_is_reported_in_the_same_frame_once()
    {
        var settings = new Cascade();
        var app = LaniakeaMenu.Create(settings, Options);
        var changes = new List<SettingChange>();
        app.Changed += changes.Add;

        app.Set(s => s.A, true);

        Assert.True(settings.B);
        Assert.Equal([("A", ChangeReason.Code), ("B", ChangeReason.Code)], // the follow-up keeps the reason of the change that caused it
            changes.Select(change => (change.Name, change.Reason)));
        Assert.Equal(1, settings.ACalls);
        Assert.Equal(2, app.Version);
        Assert.Equal(0, app.Setup.Changes.History.Count); // not the user's edit, so not in Ctrl+Z
    }

    [Fact]
    public void An_OnChange_cycle_stops_and_reports_each_setting_at_most_once()
    {
        var settings = new Cycle();
        var app = LaniakeaMenu.Create(settings, Options);
        var changes = new List<SettingChange>();
        app.Changed += changes.Add;

        app.Set(s => s.A, true); // A -> B -> A; the settle passes must not run forever

        Assert.True(app.Version <= ChangeTracker.MaxSideEffectPasses + 2);
        // A and B once each, then A's end value: B's handler flipped it back after it was reported.
        Assert.Equal(["A", "B", "A"], changes.Select(change => change.Name));
        Assert.True(settings.Calls <= ChangeTracker.MaxSideEffectPasses + 1);
        AssertListenersEndOnLiveValues(changes, settings.A, settings.B);
    }

    // The last change reported for each setting must be its live value: the bridge and Watch replicate from Changed.
    private static void AssertListenersEndOnLiveValues(List<SettingChange> changes, bool a, bool b)
    {
        Assert.Equal(a, changes.Last(change => change.Name == "A").NewValue);
        Assert.Equal(b, changes.Last(change => change.Name == "B").NewValue);
    }

    [Fact]
    public void After_an_OnChange_cycle_Watch_ends_on_the_live_value()
    {
        var settings = new Cycle();
        var app = LaniakeaMenu.Create(settings, Options);
        var changes = new List<SettingChange>();
        app.Changed += changes.Add;
        bool? watched = null;
        using var watch = app.Watch(s => s.A, value => watched = value);

        app.Set(s => s.A, true);

        Assert.False(settings.A); // B's handler flipped it back
        Assert.Equal(settings.A, watched);
        AssertListenersEndOnLiveValues(changes, settings.A, settings.B);
    }

    private sealed class Ring
    {
        // A three-way ring that never settles: it runs out of passes with values still moving.
        [Slider(0, 1000, OnChange = nameof(Next))] public int A;
        [Slider(0, 1000, OnChange = nameof(Next))] public int B;
        [Slider(0, 1000, OnChange = nameof(Next))] public int C;

        private void Next(int value)
        {
            A = (A + 1) % 1000;
            B = (B + 1) % 1000;
            C = (C + 1) % 1000;
        }
    }

    [Fact]
    public void A_cycle_that_runs_out_of_passes_still_reports_the_values_it_ended_on()
    {
        var settings = new Ring();
        var app = LaniakeaMenu.Create(settings, Options);
        var changes = new List<SettingChange>();
        app.Changed += changes.Add;

        app.Set(s => s.A, 5);

        Assert.Equal(settings.A, changes.Last(change => change.Name == "A").NewValue);
        Assert.Equal(settings.B, changes.Last(change => change.Name == "B").NewValue);
        Assert.Equal(settings.C, changes.Last(change => change.Name == "C").NewValue);
    }

    [Fact]
    public void A_wrong_OnChange_name_is_reported_with_the_member()
    {
        var error = Assert.Throws<InvalidOperationException>(() => LaniakeaMenu.Create(new BadCallback(), Options));
        Assert.Contains("[Slider] on BadCallback.Value: OnChange = \"Missing\"", error.Message);
    }

    private sealed class CaseSensitiveTabs
    {
        [Page("Main"), Tab("Audio"), Section("Upper"), Toggle] public bool Upper;
        [Tab("audio"), Section("Lower"), Toggle] public bool Lower;
    }

    [Fact]
    public void ShowPage_accepts_exact_tab_names_but_names_both_ambiguous_choices()
    {
        using var app = LaniakeaMenu.Create(new CaseSensitiveTabs(), Options);
        app.ShowPage("Main", "Audio");
        app.ShowPage("Main", "audio");

        var ambiguous = Assert.Throws<ArgumentException>(() => app.ShowPage("Main", "AuDiO"));
        var missing = Assert.Throws<ArgumentException>(() => app.ShowPage("Main", "Missing"));
        Assert.Equal(missing.ParamName, ambiguous.ParamName);
        Assert.Contains("\"Audio\"", ambiguous.Message);
        Assert.Contains("\"audio\"", ambiguous.Message);
    }

    [Fact]
    public void ShowPage_checks_the_page_and_tab_names()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options);
        Assert.Throws<ArgumentException>(() => app.ShowPage("Nope"));
        Assert.Throws<ArgumentException>(() => app.ShowPage("Main", "Nope"));
        app.ShowPage("main"); // any case; queued until the menu runs
    }

    [Fact]
    public void Bind_modes()
    {
        var toggle = new Bind(Key.F, BindMode.Toggle);
        Assert.False(toggle.IsActive);
        toggle.Tick(true);
        Assert.True(toggle.IsActive);
        toggle.Tick(true); // still held: no second switch
        Assert.True(toggle.IsActive);
        toggle.Tick(false);
        toggle.Tick(true);
        Assert.False(toggle.IsActive);

        Assert.True(new Bind(Key.F, BindMode.Always).IsActive);
        Assert.False(new Bind(Key.F, BindMode.Off).IsActive);

        var app = new Laniakea.Host.LaniakeaContext { BindsPaused = true };
        toggle.Owner = app;
        toggle.Tick(false);
        toggle.Tick(true); // pressed while typing: ignored
        Assert.False(toggle.IsActive);
        app.BindsPaused = false;
        Assert.False(toggle.IsActive);
    }

    [Fact]
    public void A_bind_is_saved_with_its_mode()
    {
        Directory.CreateDirectory(_folder);
        var path = Path.Combine(_folder, "s.json");
        new SettingsFile(MenuModel.Build(new Sample { AimKey = new Bind(Key.F, BindMode.Toggle) }), path, null).Save();

        var loaded = new Sample();
        new SettingsFile(MenuModel.Build(loaded), path, null).Load();
        Assert.Equal((Key.F, BindMode.Toggle), (loaded.AimKey.Key, loaded.AimKey.Mode));
    }
}

/// <summary>A setting handle and conditions written in code.</summary>
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class TypedApiTests : IDisposable
{
    public sealed class Sample
    {
        [Toggle] public bool Esp;
        [Slider(0, 100)] public float Range = 10;
        [Slider(0, 100, ShowIf = nameof(Esp))] public float Alpha = 1;
        [Section("Aim")] public Nested Aim = new();
    }

    public sealed class Nested
    {
        [Slider(0, 10)] public float Smooth = 2;
    }

    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-typed-{Guid.NewGuid():N}");

    public TypedApiTests()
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

    private LaniakeaOptions Options => new()
    {
        Title = "typed-" + Guid.NewGuid().ToString("N"),
        ConfigsFolder = _folder,
        AutoSave = true, SettingsFile = Path.Combine(_folder, "s.json"),
    };

    private static void Frame(LaniakeaFrame frame)
    {
        ImGui.NewFrame();
        frame.Draw();
        ImGui.Render();
    }

    [Fact]
    public void A_setting_handle_reads_sets_and_watches_one_setting()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options);
        var range = app.Setting(s => s.Range);
        var smooth = app.Setting(s => s.Aim.Smooth);
        var seen = new List<float>();
        using var watch = range.Watch(seen.Add);
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();

        range.Set(500); // kept in range
        smooth.Set(3);
        Frame(frame);

        Assert.Equal("Range", range.Name);
        Assert.Equal(100f, range.Value);
        Assert.Equal([100f], seen);
        Assert.Equal("Aim.Smooth", smooth.Name);
        Assert.Equal(3f, app.Settings.Aim.Smooth);
        Assert.Throws<ArgumentException>(() => app.Setting(s => (double)s.Range));
        app.Dispose();
    }

    [Fact]
    public void A_condition_in_code_shows_a_row_and_joins_the_attributes_condition()
    {
        var app = LaniakeaMenu.Create(new Sample(), Options);
        app.ShowIf(s => s.Range, s => s.Esp && s.Alpha > 0.5f);
        app.ShowIf(s => s.Alpha, s => s.Range > 50);
        app.EnableIf(s => s.Esp, _ => throw new InvalidOperationException("bad condition"));
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);

        Row Of(string name) => app.Setup.Model.RowsOf(name)[0];
        Assert.False(Of("Range").Visible);
        app.Set(s => s.Esp = true);
        Frame(frame);
        Assert.True(Of("Range").Visible);
        Assert.False(Of("Alpha").Visible); // Esp is on, but Range isn't over 50
        app.Set(s => s.Range = 60);
        Frame(frame);
        Assert.True(Of("Alpha").Visible);

        Assert.False(Of("Esp").Enabled); // a failed permission check must leave the row disabled
        Assert.True(app.Setup.Context.Faults.Count > 0);
        app.Dispose();
    }
}
