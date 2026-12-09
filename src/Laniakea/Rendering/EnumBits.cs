using System.Runtime.CompilerServices;

namespace Laniakea.Rendering;

/// <summary>An enum's value as bits, without boxing (<c>Convert.ToUInt64</c> boxes every call).</summary>
internal static class EnumBits<T>
{
    /// <summary>The value's bits, widened to 64.</summary>
    public static ulong Of(T value) => Unsafe.SizeOf<T>() switch
    {
        1 => Unsafe.As<T, byte>(ref value),
        2 => Unsafe.As<T, ushort>(ref value),
        4 => Unsafe.As<T, uint>(ref value),
        _ => Unsafe.As<T, ulong>(ref value),
    };
}
