using Laniakea.Host;

namespace Laniakea.Tests;

public sealed class PictureDialogHandoffTests
{
    [Fact]
    public void Cancelling_is_distinct_from_a_native_dialog_failure()
    {
        PictureDialog.CheckDialogError(0);
        const uint BufferTooSmall = 0x3003;
        var error = Assert.Throws<InvalidOperationException>(() => PictureDialog.CheckDialogError(BufferTooSmall));
        Assert.Contains("0x00003003", error.Message);
    }

    [Fact]
    public void Overlay_yields_before_picker_launch_and_ignores_a_second_choose_while_open()
    {
        var calls = new List<string>();
        var state = new PictureDialog.State { Opening = () => calls.Add("yield") };
        Action? worker = null;
        PictureDialog.Open(state, "avatar", run => { calls.Add("launch"); worker = run; },
            () => { calls.Add("pick"); return "photo.png"; });

        PictureDialog.Open(state, "other", _ => Assert.Fail("picker already open"), () => null);
        Assert.Equal(["yield", "launch"], calls);
        Assert.False(state.Done);

        Assert.IsType<Action>(worker)();
        Assert.Equal(["yield", "launch", "pick"], calls);
        Assert.True(state.Done);
        Assert.Equal("avatar", state.Owner);
        Assert.Equal("photo.png", state.Picked);
    }

    [Fact]
    public void Failed_picker_launch_clears_the_open_state_so_the_overlay_can_resume()
    {
        var state = new PictureDialog.State();
        Assert.Throws<InvalidOperationException>(() =>
            PictureDialog.Open(state, "avatar", _ => throw new InvalidOperationException("test launch failure"), () => null));
        Assert.True(state.Done);
        Assert.Null(state.Picked);
        PictureDialog.Open(state, "avatar", run => run(), () => "photo.png");
        Assert.Equal("photo.png", state.Picked);
    }

    [Fact]
    public void A_picker_that_throws_marks_the_dialog_done_and_reports_the_error()
    {
        var errors = new List<Exception>();
        var state = new PictureDialog.State { Failed = errors.Add };
        Action? worker = null;
        PictureDialog.Open(state, "avatar", run => worker = run,
            () => throw new InvalidOperationException("picker failed"));

        Assert.IsType<Action>(worker)();
        Assert.True(state.Done);
        Assert.Null(state.Picked);
        Assert.IsType<InvalidOperationException>(Assert.Single(errors));
    }
}
