using System.Reflection;
using System.Text.Json;
using Laniakea.Model;
using Laniakea.Persistence;
using Laniakea.Panels;

namespace Laniakea.Tests;

/// <summary>
/// Source generator, stage 3: what a Native AOT app gets. The sample menu (every
/// built-in control) needs no reflection: each member has a generated shape and
/// typed operations, and each saved value has generated JSON metadata.
/// </summary>
public sealed class GeneratedOnlyTests
{
    private static readonly JsonSerializerOptions GeneratedOnly = ValueJson.Make(bridge: false, reflection: false);

    public sealed record HistoryEntry(string Label, int? Count);
    public sealed class HistorySettings
    {
        [Saved] public Queue<HistoryEntry> Recent = new();
    }

    [Fact]
    public void Queued_records_keep_order_and_nulls_without_reflection()
    {
        var settings = new HistorySettings();
        settings.Recent.Enqueue(new HistoryEntry("first", null));
        settings.Recent.Enqueue(new HistoryEntry("second", 7));
        var info = ValueJson.Info<Queue<HistoryEntry>>(GeneratedOnly);
        var json = JsonSerializer.Serialize(settings.Recent, info);
        Assert.Equal(JsonSerializer.Serialize(settings.Recent), json);
        var restored = JsonSerializer.Deserialize(json, info)!;
        Assert.Equal(new HistoryEntry("first", null), restored.Dequeue());
        Assert.Equal(new HistoryEntry("second", 7), restored.Dequeue());
        Assert.Empty(restored);
    }

    [Fact]
    public void Missing_saved_metadata_identifies_the_key_before_a_write()
    {
        var error = Assert.Throws<NotSupportedException>(() =>
            Saved<LinkedList<int>>.RequireMetadata("recent", GeneratedOnly));
        Assert.Contains("recent", error.Message);
        Assert.IsType<NotSupportedException>(error.InnerException);
    }

    public static TheoryData<Type> Menus() => new() { typeof(global::Settings), typeof(global::RouteSettings), typeof(global::Waypoint) };

    [Theory]
    [MemberData(nameof(Menus))]
    public void A_menu_of_built_in_controls_needs_no_reflection(Type type)
    {
        Assert.True(Shapes.IsGenerated(type));
        var settings = Shapes.Create(type);
        var problems = new List<string>();
        foreach (var row in MenuModel.Build(settings).AllRows.Where(row => row.Member is { IsMethod: false }))
        {
            var member = row.Member!;
            if (TypeOps.Registered(member.Type) is null) problems.Add($"{member.Name}: no generated operations for {member.Type}");
            if (!row.Saved || !DefaultJson(row.Control)) continue;
            try
            {
                var info = GeneratedOnly.GetTypeInfo(member.Type);
                var back = JsonSerializer.Deserialize(JsonSerializer.Serialize(member.Get(), info), info);
                Assert.Equal(JsonSerializer.Serialize(member.Get(), info), JsonSerializer.Serialize(back, info));
            }
            catch (NotSupportedException error)
            {
                problems.Add($"{member.Name} ({member.Type}): {error.Message}");
            }
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public void The_whole_sample_menu_with_its_built_in_pages_has_generated_code_for_every_row()
    {
        var setup = Builtin.MenuSetup.Build(new global::Settings(), new LaniakeaOptions { ConfigsFolder = Temp(), ThemesFolder = Temp() });
        var problems = new List<string>();
        foreach (var row in setup.Model.AllRows.Where(row => row.Member is not null))
        {
            var member = row.Member!;
            if (!Shapes.IsGenerated(member.Target.GetType())) problems.Add($"{member.Target.GetType()}: no generated shape");
            if (!member.IsMethod && TypeOps.Registered(member.Type) is null) problems.Add($"{member.Name}: no generated operations for {member.Type}");
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems.Distinct()));
    }

    private static string Temp() => Directory.CreateTempSubdirectory("laniakea-aot-").FullName;

    [Fact]
    public void Laniakeas_own_saved_classes_get_shapes_in_the_app()
    {
        Assert.True(Shapes.IsGenerated(typeof(Bind)));
        Assert.Equal("{\"Key\":\"F\",\"Mode\":\"Toggle\"}", JsonSerializer.Serialize(new Bind(Key.F, BindMode.Toggle), GeneratedOnly.GetTypeInfo(typeof(Bind))));
    }

    // Panel state is internal and framework-owned, so the app's source generator
    // cannot describe it. It has a hand-written converter instead; without it a
    // trimmed or Native AOT app would fail as soon as it saved a panel's position.
    [Fact]
    public void Framework_owned_panel_state_saves_without_reflection()
    {
        var state = new PanelState(12.5f, 40f, 240f, 160f, Locked: true, Visible: false, Moved: true);
        var info = ValueJson.Info<PanelState>(GeneratedOnly);
        var json = JsonSerializer.Serialize(state, info);
        var back = JsonSerializer.Deserialize<PanelState>(json, info);
        Assert.Equal(state, back);
    }

    [Fact]
    public void A_panel_state_in_the_settings_values_section_uses_the_converter()
    {
        var values = new SavedValues();
        values.Get("panel.Probe", new PanelState(1, 2, 3, 4));
        var json = values.Write();
        Assert.Equal(1, json["panel.Probe"]!["X"]!.GetValue<float>());
        Assert.Equal(2, json["panel.Probe"]!["Y"]!.GetValue<float>());
    }

    [Fact]
    public void Panel_places_are_saved_without_reflection_in_the_same_json_as_before()
    {
        var state = new Laniakea.Panels.PanelState(12.5f, 40f, 300f, 120f, Locked: true, Visible: false, Moved: true);
        var info = GeneratedOnly.GetTypeInfo(typeof(Laniakea.Panels.PanelState));
        var json = JsonSerializer.Serialize(state, info);
        Assert.Equal("{\"X\":12.5,\"Y\":40,\"W\":300,\"H\":120,\"Locked\":true,\"Visible\":false,\"Moved\":true}", json);
        Assert.Equal(state, JsonSerializer.Deserialize(json, info));
        Assert.Equal(state, ValueJson.Read<Laniakea.Panels.PanelState>(ValueJson.Write(state)!));
    }

    [Fact]
    public void An_older_panel_entry_without_every_name_keeps_the_defaults()
    {
        var info = GeneratedOnly.GetTypeInfo(typeof(Laniakea.Panels.PanelState));
        var read = JsonSerializer.Deserialize("{\"X\":1,\"Y\":2,\"W\":3,\"H\":4,\"Extra\":[1]}", info);
        Assert.Equal(new Laniakea.Panels.PanelState(1, 2, 3, 4), read);
    }

    // Private nested classes: generated code can't name them, so they are read by reflection.
    private sealed class Hidden
    {
        [Text] public string Name = "a";
    }

    private sealed class WithHiddenList
    {
        [ListOf(typeof(Hidden))] public List<Hidden> Items = [new()];
    }

    [Fact]
    public void A_list_of_a_class_without_a_shape_still_works_by_reflection_each_time_it_is_built()
    {
        for (var i = 0; i < 3; i++)
        {
            var row = MenuModel.Build(new WithHiddenList()).AllRows.Single(r => r.Member?.Name == nameof(WithHiddenList.Items));
            Assert.IsType<Lists.ListControl<Hidden>>(row.Control);
            Assert.Equal("[{\"Name\":\"a\"}]", row.Control.Save(row.Member)!.ToJsonString());
        }
    }

    // A control whose saving needs what a Native AOT app doesn't have.
    public sealed class NoAotControl : Control<int>
    {
        public override void Draw(ControlContext context, ref int value) { }
        public override System.Text.Json.Nodes.JsonNode? ToJson(int value) => throw new NotSupportedException("needs reflection");
    }

    public sealed class NoAotAttribute([System.Runtime.CompilerServices.CallerLineNumber] int line = 0, [System.Runtime.CompilerServices.CallerFilePath] string file = "")
        : ControlAttribute<NoAotControl>(line, file);

    public sealed class NoAotSettings
    {
        [NoAot] public int Count;
    }

    [Fact]
    public void A_saved_value_that_cannot_be_written_without_reflection_is_named_at_start_up()
    {
        var settings = new NoAotSettings();
        var row = MenuModel.Build(settings).AllRows.Single(r => r.Member?.Name == nameof(NoAotSettings.Count));
        Assert.Equal("NoAotSettings.Count can't be saved. needs reflection", Builtin.MenuSetup.SavedProblem(settings, row));
    }

    // The control writes its value with Control<T>'s default ToJson (not its own).
    private static bool DefaultJson(Control control)
    {
        var method = control.GetType().GetMethod(nameof(Control<int>.ToJson), BindingFlags.Public | BindingFlags.Instance);
        return method?.DeclaringType is { IsGenericType: true } declaring && declaring.GetGenericTypeDefinition() == typeof(Control<>);
    }
}
