using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Laniakea.Model;

// Only the JIT reflection fallback uses runtime interface maps. Generated
// row bindings carry the corresponding compiler-resolved aliases instead.
internal static class PropertySelector
{
    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "Only called by ReflectedMember with reflection fallback enabled.")]
    public static bool Matches(PropertyInfo selected, PropertyInfo candidate, Type runtimeType, bool variant)
    {
        var contract = selected.DeclaringType!;
        var getter = selected.GetMethod;
        if (getter is null || candidate.GetMethod is not { } accessor ||
            !contract.IsAssignableFrom(runtimeType) || !candidate.DeclaringType!.IsAssignableFrom(runtimeType))
            return false;

        if (contract.IsInterface)
        {
            var exact = variant ? VariantContract(contract, runtimeType) : contract;
            if (exact is null || (!variant && !Interfaces(runtimeType).Contains(exact))) return false;
            var map = runtimeType.GetInterfaceMap(exact);
            var position = variant
                ? Array.FindIndex(map.InterfaceMethods, method => method.HasSameMetadataDefinitionAs(getter))
                : Array.IndexOf(map.InterfaceMethods, getter);
            if (position < 0 || map.TargetMethods[position] is not { } target) return false;
            getter = target;
        }

        return getter.GetBaseDefinition().Equals(accessor.GetBaseDefinition());
    }

    // Only one implemented closure may supply a covariance-only view. An exact
    // implementation (even without a menu row) blocks substitution by variance.
    public static Type? VariantContract(Type selected, Type runtimeType)
    {
        if (!selected.IsInterface || !selected.IsConstructedGenericType) return null;
        var definition = selected.GetGenericTypeDefinition();
        var expected = selected.GetGenericArguments();
        Type? found = null;
        foreach (var candidate in Interfaces(runtimeType))
        {
            if (candidate == selected) return null;
            if (!candidate.IsConstructedGenericType || candidate.GetGenericTypeDefinition() != definition ||
                !selected.IsAssignableFrom(candidate))
                continue;
            var actual = candidate.GetGenericArguments();
            if (!expected.Where((type, i) => !type.IsAssignableFrom(actual[i])).Any())
            {
                if (found is not null) return null;
                found = candidate;
            }
        }

        return found;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Only enumerate the concrete runtime type's implemented interfaces; generated aliases root the supported contracts.")]
    private static Type[] Interfaces(Type type) => type.GetInterfaces();
}
