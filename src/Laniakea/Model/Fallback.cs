using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Laniakea.Model;

/// <summary>
/// Whether Laniakea UI may fall back to reflection for what the source generator
/// didn't describe. On in a normal build; off in a trimmed or Native AOT app
/// (the Laniakea package's build file sets the switch, and the trimmer then
/// removes the reflection code). When it is off, an uncovered type is an
/// error that names it instead of a silent reflection call that may fail.
/// </summary>
internal static class Fallback
{
    public const string Switch = "Laniakea.ReflectionFallback";

    [FeatureSwitchDefinition(Switch)]
    [FeatureGuard(typeof(RequiresUnreferencedCodeAttribute))]
    [FeatureGuard(typeof(RequiresDynamicCodeAttribute))]
    public static bool Allowed { get; } =
        AppContext.TryGetSwitch(Switch, out var on) ? on : RuntimeFeature.IsDynamicCodeSupported;

    /// <summary>The fallback's warning text for its [Requires...] attributes.</summary>
    public const string Reason = "Reflection fallback for types the source generator didn't describe; off in trimmed and Native AOT apps.";

    /// <summary>The error when the fallback is off and <paramref name="what"/> needs it.</summary>
    public static NotSupportedException Missing(string what, string fix) =>
        new($"{what}: a trimmed or Native AOT app can't use reflection for it. {fix}");
}
