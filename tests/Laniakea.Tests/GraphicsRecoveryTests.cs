using Laniakea.Overlay;
using SharpGen.Runtime;

namespace Laniakea.Tests;

public sealed class GraphicsRecoveryTests
{
    private static SharpGenException DeviceError(uint code) =>
        new(new Result(unchecked((int)code)), "simulated DXGI result", null);

    [Fact]
    public void Removed_or_reset_replacements_retry_only_within_the_shared_budget()
    {
        var policy = new GraphicsRecovery(3);
        var removed = DeviceError(0x887A0005);
        var reset = DeviceError(0x887A0007);
        var preparations = 0;
        void Prepare() => preparations++;

        Assert.False(policy.TryRebuild(removed, Prepare, () => throw reset, out var retry));
        Assert.Same(reset, retry);
        Assert.True(policy.TryRebuild(retry!, Prepare, () => { }, out retry));
        Assert.Null(retry);
        Assert.Same(reset, Assert.Throws<SharpGenException>(() =>
            policy.TryRebuild(removed, Prepare, () => throw reset, out _)));
        Assert.Same(removed, Assert.Throws<SharpGenException>(() =>
            policy.TryRebuild(removed, Prepare, () => { }, out _)));
        Assert.Equal(3, preparations);

        policy.Presented();
        Assert.True(policy.TryRebuild(removed, Prepare, () => { }, out _));
    }

    [Fact]
    public void Unexpected_rebuild_and_teardown_errors_are_never_reclassified()
    {
        var removed = DeviceError(0x887A0005);
        var invalidCall = DeviceError(0x887A0001);
        var hung = DeviceError(0x887A0006);
        var policy = new GraphicsRecovery(3);
        foreach (var error in new[] { invalidCall, hung })
            Assert.Same(error, Assert.Throws<SharpGenException>(() =>
                policy.TryRebuild(removed, () => { }, () => throw error, out _)));

        Assert.Same(removed, Assert.Throws<SharpGenException>(() =>
            policy.TryRebuild(removed, () => throw removed, () => Assert.Fail("must not rebuild"), out _)));
    }
}
