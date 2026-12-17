using System.Collections.ObjectModel;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using Laniakea.Bridge;
using Laniakea.Tests.Shared;

namespace Laniakea.Tests;

public sealed class BridgeAuditTests
{
    private enum ByteMode : byte { Off, On }

    [Fact]
    public async Task The_test_menu_pipe_is_explicitly_owned_by_the_Windows_account()
    {
        TestCategories.RequireWindows();
        var name = "account-owner-" + Guid.NewGuid().ToString("N");
        using var menu = new FakeMenu(name);
        using var client = new NamedPipeClientStream(".", Wire.PipeName(name), PipeDirection.InOut, PipeOptions.Asynchronous);
        await client.ConnectAsync(5_000, TestContext.Current.CancellationToken);

        // Read the actual connected object's policy, not the token's default owner
        // (which can be an administrators group instead of the account SID).
        var security = client.GetAccessControl();
        using var me = WindowsIdentity.GetCurrent();
        Assert.Equal(me.User, security.GetOwner(typeof(SecurityIdentifier)));
        var network = new SecurityIdentifier(WellKnownSidType.NetworkSid, null);
        var rules = security.GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier))
            .Cast<PipeAccessRule>().ToArray();
        Assert.Contains(rules, rule => rule.AccessControlType == AccessControlType.Deny &&
            rule.IdentityReference.Equals(network) && rule.PipeAccessRights == PipeAccessRights.FullControl);
        Assert.Contains(rules, rule => rule.AccessControlType == AccessControlType.Allow &&
            rule.IdentityReference.Equals(me.User) && rule.PipeAccessRights == PipeAccessRights.FullControl);
        Assert.Equal(2, rules.Length);
    }

    [Fact]
    public void Unsupported_concrete_collection_uses_the_conversion_fallback()
    {
        Assert.False(Values.TryParse<Collection<int>>("[1,2]", out _));
    }

    [Fact]
    public void Interface_list_and_supported_scalar_items_follow_the_codec_contract()
    {
        Assert.True(Values.TryParse<IList<int>>("[1,2]", out var ids));
        Assert.Equal([1, 2], ids);

        var date = new DateTime(2026, 12, 17, 15, 20, 0, DateTimeKind.Utc);
        EqualAcrossCodecs(new[] { date });
        EqualAcrossCodecs(new[] { 'a', '\t' });
        EqualAcrossCodecs(new[] { float.NaN, float.PositiveInfinity, 2f });
    }

    private static void EqualAcrossCodecs<T>(T[] data)
    {
        Assert.True(Values.TryParse<T[]>(BridgeText.Format(data), out var game));
        Assert.Equal(data, game);
        Assert.True(BridgeText.TryParse<T[]>(Values.Format(data), out var menu));
        Assert.Equal(data, menu);
    }

    [Fact]
    public void Out_of_range_enum_codes_do_not_silently_wrap()
    {
        Assert.False(Values.TryParse<ByteMode>("256", out _));
        Assert.False(Values.TryParse<ByteMode[]>("[256]", out _));
    }

    [Fact]
    public void Queued_telemetry_coalesces_without_reordering_other_lines()
    {
        using var buffer = new BufferedLines(3, byteLimit: 700);
        Assert.True(buffer.TryAdd("value 1", "Players"));
        Assert.True(buffer.TryAdd("note"));
        Assert.True(buffer.TryAdd("value 2", "Players"));
        Assert.Equal(2, buffer.Count);
        Assert.True(buffer.TryTake(out var message, 0, TestContext.Current.CancellationToken));
        Assert.Equal("note", message);
        Assert.True(buffer.TryTake(out message, 0, TestContext.Current.CancellationToken));
        Assert.Equal("value 2", message);
        Assert.False(buffer.TryTake(out _, 0, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Outgoing_buffer_enforces_the_aggregate_budget_and_reclaims_consumed_space()
    {
        using var buffer = new BufferedLines(10, byteLimit: 210);
        var text = new string('x', 30); // normal-sized lines; a deliberately tiny test budget
        Assert.True(buffer.TryAdd(text));
        Assert.False(buffer.TryAdd(text));
        Assert.True(buffer.TryTake(out _, 0, TestContext.Current.CancellationToken));
        Assert.True(buffer.TryAdd(text));
    }

    [Fact]
    public void A_blocked_log_sink_cannot_accumulate_an_unlimited_backlog()
    {
        var lines = new List<string>();
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var token = TestContext.Current.CancellationToken;
        var log = new LaniakeaLog(10, "unused", (_, line, _) =>
        {
            entered.Set();
            release.Wait(token);
            lines.Add(line);
        });
        try
        {
            log.Info("start");
            Assert.True(entered.Wait(TimeSpan.FromSeconds(5), token));
            for (var i = 0; i < LaniakeaLog.PendingFileEntryLimit + 20; i++)
                log.Info("normal entry " + i);
            Assert.Equal(10, log.Entries.Count);
        }
        finally
        {
            release.Set();
            Assert.True(log.Flush(TimeSpan.FromSeconds(5)));
        }

        Assert.Equal(LaniakeaLog.PendingFileEntryLimit + 2, lines.Count);
        Assert.Contains("skipped 20 lines", lines[^1]);
    }

    private class BaseSettings
    {
        [Toggle, SavedAs("BaseEnabled")] public bool Enabled;
    }

    private sealed class DerivedSettings : BaseSettings
    {
        [Toggle, SavedAs("DerivedEnabled")] public new bool Enabled;
        [Toggle, SavedAs("Remembered")] public bool Regular;
    }

    [Fact]
    public void Shared_names_resolve_hidden_members_consistently_without_renaming_ordinary_settings()
    {
        var settings = new DerivedSettings();
        using var app = LaniakeaMenu.Create(settings, new LaniakeaOptions { Title = "Bridge audit " + Guid.NewGuid() });
        var game = new GameSettings(app.Setup, () => { });
        var initial = game.SlotsFrom(0).Where(pair => pair.Available).ToDictionary(pair => pair.Name, pair => pair.Value);
        Assert.Equal(["BaseEnabled", "DerivedEnabled", "Regular"], initial.Keys.Order().ToArray());
        var changed = new List<string?>();
        app.Changed += change => changed.Add(game.NameFor(change));
        Assert.NotNull(game.Put("Enabled", "true"));
        Assert.Null(game.Put("BaseEnabled", "true"));
        Assert.True(((BaseSettings)settings).Enabled);
        Assert.False(settings.Enabled);
        Assert.Null(game.Put("DerivedEnabled", "true"));
        Assert.True(settings.Enabled);
        app.Set(s => s.Regular, true);
        Assert.Equal(["BaseEnabled", "DerivedEnabled", "Regular"], changed);
    }

    private sealed class SyncGroup
    {
        [Text] public string? Value = "start";
    }

    private sealed class SyncSettings
    {
        [Section("Left")] public SyncGroup? Left = new();
        [Section("Right")] public SyncGroup? Right = new();
    }

    [Fact]
    public void Resync_cursor_keeps_the_next_setting_when_a_preceding_owner_is_missing()
    {
        var settings = new SyncSettings();
        using var app = LaniakeaMenu.Create(settings, new LaniakeaOptions { Title = "Bridge audit " + Guid.NewGuid() });
        var game = new GameSettings(app.Setup, () => { });
        var before = game.SlotsFrom(0).ToArray();
        Assert.Equal(2, before.Length);
        if (before[0].Name == "Left.Value")
        {
            settings.Left = null;
            settings.Right!.Value = null;
        }
        else
        {
            settings.Right = null;
            settings.Left!.Value = null;
        }

        // The next resync part starts at the same slot. A live, null value is
        // still a setting; it is not the same as a missing nested owner.
        Assert.False(game.SlotsFrom(0).First().Available);
        var next = Assert.Single(game.SlotsFrom(1));
        Assert.Equal(before[1].Name, next.Name);
        Assert.True(next.Available);
        Assert.Null(next.Value);
    }

    [Fact]
    public void A_setting_type_mismatch_has_a_short_diagnostic()
    {
        using var app = LaniakeaMenu.Create(new DerivedSettings(), new LaniakeaOptions { Title = "Bridge audit " + Guid.NewGuid() });
        var game = new GameSettings(app.Setup, () => { });
        var result = game.Put("Regular", string.Concat(Enumerable.Repeat("ordinary item description ", 40)));
        Assert.NotNull(result);
        Assert.Contains("isn't a bool", result);
        Assert.InRange(result.Length, 1, 256);
    }
}
