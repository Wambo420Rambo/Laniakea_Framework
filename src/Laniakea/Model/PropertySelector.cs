using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Laniakea.Model;

// Only the JIT reflection fallback uses runtime interface maps. Generated
// row bindings carry the corresponding compiler-resolved aliases instead.
internal static class PropertySelector
{
    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "Only called by ReflectedMember with reflection fallback enabled.")]
    public static bool Matches(PropertyInfo selected, PropertyInfo candidate, Type runtimeType)
    {
        var contract = selected.DeclaringType!;
        var getter = selected.GetMethod;
        if (getter is null || candidate.GetMethod is not { } accessor ||
            !contract.IsAssignableFrom(runtimeType) || !candidate.DeclaringType!.IsAssignableFrom(runtimeType))
            return false;

        if (contract.IsInterface)
        {
            var map = runtimeType.GetInterfaceMap(contract);
            var position = Array.IndexOf(map.InterfaceMethods, getter);
            if (position < 0 || map.TargetMethods[position] is not { } target) return false;
            getter = target;
        }

        return getter.GetBaseDefinition().Equals(accessor.GetBaseDefinition());
    }
}
