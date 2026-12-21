using System.Numerics;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ImGuiNET;
using Laniakea.Audio;
using Laniakea.Configs;
using Laniakea.Lists;
using Laniakea.Model;
using Laniakea.Persistence;
using Laniakea.Rendering;

namespace Laniakea.Tests;

// Text fields, explicit nulls, the sound decoder's start capacity, the list template
// across threads, and settling by JSON name.
[Collection(TestCategories.WindowsDesktopCollection)]
public sealed class MixedEdgeCaseTests : IDisposable
{
    private readonly IntPtr _context;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"laniakea-mixed-{Guid.NewGuid():N}");
    private string FilePath => Path.Combine(_folder, "s.json");

    public MixedEdgeCaseTests()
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

    private LaniakeaApp<T> App<T>(T settings) where T : class => LaniakeaMenu.Create(settings, new LaniakeaOptions
    {
        Title = "reviewfix-" + Guid.NewGuid().ToString("N"),
        ConfigsPage = false,
        ThemePage = false,
        ErrorDialog = ErrorDialog.Never,
        AutoSave = true, SettingsFile = FilePath,
    });

    // ── 1: a text longer than MaxLength is shown, not cut ─────────────────

    private sealed class LongText
    {
        [Text(MaxLength = 8)] public string Name = "0123456789ABCDEF";
        [Text(Lines = 3, MaxLength = 8)] public string Notes = "0123456789ABCDEF";
    }

    [Fact]
    public void Drawing_a_text_longer_than_its_max_length_keeps_it_whole()
    {
        var settings = new LongText();
        using var app = App(settings);
        var changes = new List<SettingChange>();
        app.Changed += changes.Add;
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        for (var i = 0; i < 5; i++) Frame(frame);

        Assert.Equal("0123456789ABCDEF", settings.Name);
        Assert.Equal("0123456789ABCDEF", settings.Notes);
        Assert.DoesNotContain(changes, change => change.Reason == ChangeReason.User);
    }

    [Fact]
    public void An_edit_can_not_make_a_text_longer_than_the_larger_of_its_limit_and_its_length()
    {
        Assert.Equal(8, TextInput.LimitFor("abc", 8));
        Assert.Equal(16, TextInput.LimitFor("0123456789ABCDEF", 8)); // an over-long value is kept whole
        Assert.Equal(1, TextInput.LimitFor(null, 0));
        Assert.Equal("01234567", TextInput.Clip("0123456789", 8));
        Assert.Equal("0123456", TextInput.Clip("0123456\uD83D\uDE00", 8)); // never half a surrogate pair
    }

    // ── 2: an explicit null only loads where null is a value ──────────────

    private sealed class NonNullable
    {
        [Text] public string Name = "kept";
        [Keybind] public Bind AimKey = new(Key.F, BindMode.Hold);
        [TextList] public List<string> Words = ["a"];
        [Saved] public List<int> Numbers = [1];
        [Saved] public float? Ratio = 2f;
        [Picture] public string? Background = "old.png";
    }

    [Fact]
    public void An_explicit_null_in_the_file_keeps_non_nullable_values()
    {
        File.WriteAllText(FilePath,
            """{"settings":{"Name":null,"AimKey":null,"Words":null,"Numbers":null,"Ratio":null,"Background":null}}""");
        var settings = new NonNullable();
        new SettingsFile(MenuModel.Build(settings), FilePath, null).Load();

        Assert.Equal("kept", settings.Name);
        Assert.NotNull(settings.AimKey);
        Assert.Equal(Key.F, settings.AimKey.Key);
        Assert.Equal(["a"], settings.Words);
        Assert.Equal([1], settings.Numbers);
        Assert.Null(settings.Ratio);       // a Nullable<T> number: null is a value
        Assert.Null(settings.Background);  // a picture: null is "no picture"
    }

    [Fact]
    public void A_config_code_with_null_can_not_null_a_bind_or_a_string()
    {
        var settings = new NonNullable();
        var model = MenuModel.Build(settings);
        var sharing = new ConfigSharing(() => model.AllRows, "reviewfix");
        var import = sharing.Prepare(JsonNode.Parse("""{"Name":null,"AimKey":null,"Words":null,"Numbers":null}""")!.AsObject());
        sharing.Apply(import);

        Assert.Equal("kept", settings.Name);
        Assert.NotNull(settings.AimKey);
        Assert.Equal(["a"], settings.Words);
        Assert.Equal([1], settings.Numbers);
        Assert.DoesNotContain(import.Edits, edit => edit.Row.Member!.Name is nameof(NonNullable.Name) or nameof(NonNullable.AimKey));
    }

    // ── 4: the OGG header doesn't decide how much is reserved up front ────

    [Fact]
    public void A_claimed_length_reserves_only_the_start_capacity()
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var samples = SoundDecoder.ReadAll(totalSamples: SoundDecoder.MaxSamples / 2 - 1, channels: 2,
            (buffer, offset, count) => 0, SoundDecoder.MaxSamples);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Empty(samples);
        Assert.InRange(allocated, 0, 16L * 1024 * 1024); // was 256 MB for this header
    }

    [Fact]
    public void A_sound_longer_than_the_start_capacity_still_reads_whole()
    {
        var left = SoundDecoder.InitialCapacity + 10_000;
        var samples = SoundDecoder.ReadAll(totalSamples: left / 2, channels: 2, (buffer, offset, count) =>
        {
            var n = Math.Min(count, left);
            left -= n;
            return n;
        }, SoundDecoder.MaxSamples);
        Assert.Equal(SoundDecoder.InitialCapacity + 10_000, samples.Length);
    }

    // ── 5: one list template, also when two threads sanitize at once ──────

    public sealed class Ranged
    {
        [Slider(0, 10)] public float X;
        [Keybind] public Bind Key = new(Laniakea.Key.None, BindMode.Hold);
    }

    [Fact]
    public void Sanitizing_one_list_from_several_threads_is_safe()
    {
        var control = (ListControl<Ranged>)new ListOfAttribute(typeof(Ranged)).CreateControl(typeof(List<Ranged>));
        control.Reserve(Key.Insert, Key.End);
        var errors = new System.Collections.Concurrent.ConcurrentQueue<Exception>();
        var threads = Enumerable.Range(0, 8).Select(_ => new Thread(() =>
        {
            try
            {
                for (var i = 0; i < 200; i++)
                {
                    var list = new List<Ranged> { new() { X = 99, Key = new Bind(Key.Insert, BindMode.Toggle) } };
                    control.Sanitize(ref list);
                    if (list[0].X != 10f || list[0].Key.Key != Key.None) throw new InvalidOperationException("not sanitized");
                }
            }
            catch (Exception error) { errors.Enqueue(error); }
        })).ToList();
        threads.ForEach(thread => thread.Start());
        threads.ForEach(thread => thread.Join());
        Assert.Empty(errors);
    }

    // ── 6: settling a list by the item member's JSON name ─────────────────

    public sealed class Renamed
    {
        [JsonPropertyName("s"), Slider(0, 100)] public float Smooth;
    }

    private sealed class WithRenamed
    {
        [ListOf(typeof(Renamed))] public List<Renamed> Items = [new()];
    }

    [Fact]
    public void A_full_check_after_editing_a_renamed_item_member_reports_nothing_more()
    {
        var settings = new WithRenamed();
        using var app = App(settings);
        var frame = app.Attach(new FakeBackend());
        Fonts.UseBuiltIn();
        Frame(frame);
        var list = app.Setup.Model.AllRows.Select(row => row.Control).OfType<ListControl<Renamed>>().Single();
        list.OpenAll();
        Frame(frame);
        Frame(frame);
        var leaf = list.ItemRows.Single(row => row.Member?.Name == nameof(Renamed.Smooth));

        settings.Items[0].Smooth = 25;
        Assert.Equal(nameof(Renamed.Smooth), Assert.Single(app.Setup.Changes.Check(ChangeReason.User, [leaf])).Name);
        Assert.Empty(app.Setup.Changes.Check(ChangeReason.User));
    }
}
