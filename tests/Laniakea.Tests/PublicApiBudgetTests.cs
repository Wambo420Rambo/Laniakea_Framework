using System.Reflection;
using Laniakea.Rendering;

namespace Laniakea.Tests;

/// <summary>
/// Public surface rules: the approved implementation types stay internal, no
/// public type sits in an implementation namespace, and the public surface may
/// not grow past the frozen counts.
/// <para>These are the official frozen ceilings (owner decision 2026-12-06: the
/// 80/300/500-600 target is replaced by these numbers). Raising a ceiling needs
/// an explicit owner decision.</para>
/// </summary>
public class PublicApiBudgetTests
{
    private static readonly Assembly Library = typeof(LaniakeaMenu).Assembly;

    private const int PublicTypeCeiling = 106; // +2 MenuShell, MenuPage, owner decision 2026-12-10 (own sidebar, layout and runtime theme); +1 RuntimeIdentity (2026-12-08); +2 Glyphs, FontFiles, owner decision 2026-12-09 (scripts and own fonts); +3 MenuParts, ThemePageParts, ScreenCorner, owner decision 2026-12-09 (10/10 list: the developer decides)
    private const int NonEnumMemberCeiling = 759; // +1 observable Clipboard.TrySetText
    // // +2 LaniakeaApp.Translate, LaniakeaApp.NotificationCorner, owner decision 2026-12-13 (1.3.1, runtime language and corner); +26 MenuShell, MenuPage, DrawSidebar, DrawLayout, LaniakeaApp.Theme, PageList.Insert, owner decision 2026-12-10 (own sidebar, layout and runtime theme); +11 LaniakeaOptions menu frame and start values, owner decision 2026-12-09 (10/10 list); +16 identity API, +4 storage/picture options (DataDirectory, PictureFolder, StorePickedPictures, Keep overload); +8 owner decision 2026-12-09 (Glyphs, Fonts, FontFiles x5, ExclusiveFullscreen)
    private const int PublicApiLineCeiling = 1092; // +1 observable Clipboard.TrySetText; +1 LaniakeaOptions.MaxFrameRate (frame-rate cap)
    // // +2 LaniakeaApp.Translate, LaniakeaApp.NotificationCorner, owner decision 2026-12-13 (1.3.1, runtime language and corner); +1 LaniakeaOptions.FlipModelSwapChain, owner decision 2026-12-11 (1.3.0, experimental); +1 ChangeReason.Redo, owner decision 2026-12-10 (Ctrl+Y redo); +28 owner decision 2026-12-10 (own sidebar, layout and runtime theme); +31 owner decision 2026-12-09 (10/10 list): MenuParts, ThemePageParts, ScreenCorner, 11 LaniakeaOptions; 2026-12-08 identity and storage API; +17 owner decision 2026-12-09: Glyphs, FontFiles, LaniakeaOptions.Glyphs/Fonts, ExclusiveFullscreen

    // The attach host owns draw-data submission; exactly this one safe-point method
    // lets it say when Laniakea can release textures. Keep the general ceilings.
    private const string AttachSubmissionSafePoint = "Laniakea.LaniakeaFrame.CompleteFrame() -> System.Void";

    private static readonly string[] TypeKinds =
        ["sealed class ", "static class ", "abstract class ", "interface ", "struct ", "enum ", "class ", "delegate "];

    private static readonly string[] BannedNamespaces =
    [
        "Laniakea.Model", "Laniakea.Host", "Laniakea.Overlay", "Laniakea.Configs", "Laniakea.Theming",
        "Laniakea.Lists", "Laniakea.Panels", "Laniakea.Layout", "Laniakea.Shell", "Laniakea.Input",
    ];

    // The explicit list. Each one is a concrete control or drawing helper,
    // not extension API. Laniakea.TextDropdownControl is included too.
    private static readonly Type[] InternalizedImplementationTypes =
    [
        typeof(ToggleControl), typeof(FloatSliderControl), typeof(IntSliderControl),
        typeof(RangeSliderControl), typeof(DropdownControl), typeof(EnumDropdownControl<>),
        typeof(FlagsDropdownControl<>), typeof(ColorControl), typeof(TextControl),
        typeof(TextAreaControl), typeof(TextDropdownControl), typeof(TextListControl),
        typeof(KeybindControl), typeof(BindControl), typeof(ProfileControl),
        typeof(NumberControl<>), typeof(DateControl), typeof(DateTimeControl),
        typeof(TimeControl), typeof(TimeSpanControl), typeof(VolumeControl),
        typeof(NumberRange), typeof(Avatar), typeof(EnumBits<>), typeof(EnumText<>),
        typeof(NumberText),
    ];

    [Fact]
    public void Every_approved_implementation_type_is_internal()
    {
        var stillPublic = InternalizedImplementationTypes
            .Where(type => type.IsPublic || type.IsNestedPublic)
            .Select(type => type.FullName)
            .ToList();

        Assert.True(stillPublic.Count == 0,
            "These implementation types are public again:\n" + string.Join("\n", stillPublic));
    }

    // SliderView.Draw(ControlContext, SliderRange, ref float, TextCache<float>) is
    // public extension API, so these two parameter types are approved public.
    [Fact]
    public void The_slider_extension_types_stay_public()
    {
        Assert.True(typeof(SliderRange).IsPublic);
        Assert.True(typeof(TextCache<float>).IsPublic);
    }

    [Fact]
    public void No_public_type_is_in_an_implementation_namespace()
    {
        var offenders = Library.GetExportedTypes()
            .Where(type => type.Namespace is { } space && BannedNamespaces.Contains(space))
            .Select(type => type.FullName)
            .ToList();

        Assert.True(offenders.Count == 0,
            "Move these out of the public surface:\n" + string.Join("\n", offenders));
    }

    [Fact]
    public void The_public_surface_is_within_its_frozen_ceiling()
    {
        var snapshot = File.ReadAllLines(Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "../../../", "PublicApi.txt")));
        Assert.Single(snapshot, line => line == AttachSubmissionSafePoint);
        var lines = snapshot.Where(line => line != AttachSubmissionSafePoint).ToArray();
        var types = Library.GetExportedTypes();
        var nonEnumMembers = NonEnumMemberLines(lines);

        Assert.True(types.Length <= PublicTypeCeiling,
            $"Public types grew to {types.Length}; the frozen ceiling is {PublicTypeCeiling}.");
        Assert.True(nonEnumMembers <= NonEnumMemberCeiling,
            $"Public non-enum members grew to {nonEnumMembers}; the frozen ceiling is {NonEnumMemberCeiling}.");
        Assert.True(lines.Length <= PublicApiLineCeiling,
            $"PublicApi.txt grew to {lines.Length} lines; the frozen ceiling is {PublicApiLineCeiling}.");
    }

    // Same shapes the classifier counts: type declarations are not members, and
    // enum constants are not non-enum members.
    private static int NonEnumMemberLines(IReadOnlyList<string> lines)
    {
        var enumPrefixes = Library.GetExportedTypes()
            .Where(type => type.IsEnum)
            .Select(type => type.FullName + ".")
            .ToArray();

        return lines.Count(line =>
            !TypeKinds.Any(kind => line.StartsWith(kind, StringComparison.Ordinal))
            && !enumPrefixes.Any(prefix => line.StartsWith(prefix, StringComparison.Ordinal)));
    }
}
