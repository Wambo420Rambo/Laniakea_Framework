using Laniakea.Host;

namespace Laniakea.Tests;

public class LaniakeaOptionsTests
{
    [Fact]
    public void Defaults_are_valid() => new LaniakeaOptions().Validate();

    [Fact]
    public void Auto_is_the_default_error_dialog() => Assert.Equal(ErrorDialog.Auto, new LaniakeaOptions().ErrorDialog);

    [Fact]
    public void No_panic_key_is_allowed() => new LaniakeaOptions { PanicKey = Key.None }.Validate();

    [Fact]
    public void Menu_key_is_required()
    {
        var error = Assert.Throws<InvalidOperationException>(() => new LaniakeaOptions { MenuKey = Key.None }.Validate());
        Assert.Contains("MenuKey can't be None", error.Message);
    }

    [Fact]
    public void Menu_and_panic_key_must_differ()
    {
        var options = new LaniakeaOptions { MenuKey = Key.F1, PanicKey = Key.F1 };
        var error = Assert.Throws<InvalidOperationException>(options.Validate);
        Assert.Contains("both F1", error.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    [InlineData(120)]
    [InlineData(1000)]
    public void A_frame_rate_cap_of_zero_or_15_to_1000_is_valid(int rate) =>
        new LaniakeaOptions { MaxFrameRate = rate }.Validate();

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    [InlineData(1001)]
    public void Any_other_frame_rate_cap_is_refused(int rate)
    {
        var error = Assert.Throws<InvalidOperationException>(() => new LaniakeaOptions { MaxFrameRate = rate }.Validate());
        Assert.Contains("MaxFrameRate", error.Message);
    }
}
