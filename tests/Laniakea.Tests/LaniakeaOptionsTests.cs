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
}
