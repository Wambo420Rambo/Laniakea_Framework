namespace Laniakea.Tests;

/// <summary>
/// The xUnit trait values used to split the suite. Filter on Windows with, for
/// example, <c>dotnet test -- --filter-trait "Category=Windows"</c>.
/// <para><see cref="Windows"/> runs on any Windows machine. <see cref="Desktop"/>
/// needs an interactive desktop and foreground window. <see cref="GPU"/> needs
/// DX11 and prefers WARP. <see cref="Slow"/> is an end-to-end smoke test.</para>
/// </summary>
internal static class TestCategories
{
    /// <summary>The trait name every category uses.</summary>
    public const string Name = "Category";

    /// <summary>Any Windows runner; no interactive desktop required.</summary>
    public const string Windows = "Windows";

    /// <summary>Needs an interactive desktop and a real foreground window.</summary>
    public const string Desktop = "Desktop";

    /// <summary>Needs DX11; the test uses WARP where it can.</summary>
    public const string GPU = "GPU";

    /// <summary>Renders with WARP and compares the pictures with the baselines in tests/Laniakea.Tests/Visuals.</summary>
    public const string Visual = "Visual";

    /// <summary>Longer end-to-end smoke test.</summary>
    public const string Slow = "Slow";

    /// <summary>The collection that serializes every window, desktop and GPU test.</summary>
    public const string WindowsDesktopCollection = "Windows desktop";

    /// <summary>The collection that measures frame times: it runs alone, without other tests taking the CPU.</summary>
    public const string PerformanceCollection = "Performance";

    /// <summary>Skips the calling test unless this is real Windows.</summary>
    public static void RequireWindows() =>
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Needs real Windows.");

    /// <summary>The environment variable that turns the <see cref="Desktop"/> tests on.</summary>
    public const string DesktopSwitch = "LANIAKEA_DESKTOP_TESTS";

    /// <summary>
    /// Skips the calling test unless <see cref="DesktopSwitch"/> is <c>1</c>.
    /// When qualification is requested, an unsuitable host fails explicitly.
    /// These tests move the real mouse and foreground window; use an idle desktop.
    /// </summary>
    public static void RequireDesktop()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable(DesktopSwitch) == "1",
            $"Needs an idle interactive Windows desktop; set {DesktopSwitch}=1 to run it.");
        Assert.True(OperatingSystem.IsWindows() && Environment.UserInteractive,
            "Desktop qualification requires an idle interactive Windows session; use the headless suite otherwise.");
    }

    /// <summary>Skips the calling test unless DX11 is available; WARP counts.</summary>
    public static void RequireDx11() =>
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Needs Windows and DX11 (WARP is enough).");
}
