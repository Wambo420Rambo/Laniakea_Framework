using System.Runtime.CompilerServices;
using Laniakea.Model;

namespace Laniakea;

/// <summary>
/// Pick one option from a list. Two ways to use it:
/// <list type="bullet">
/// <item>On an <c>enum</c> field, with no arguments: the options are the enum's
/// values, labelled from their names (<c>LowestHealth</c> → "Lowest health").
/// <c>[Dropdown] public TargetMode Mode;</c></item>
/// <item>On a <c>[Flags]</c> enum field: a multi-select list with a check box per
/// flag. <c>[Dropdown] public EspFlags Flags = EspFlags.Scoped | EspFlags.Flashed;</c></item>
/// <item>On an <c>int</c> field, with the options listed: the field holds the index.
/// <c>[Dropdown("Closest enemy", "Lowest health", "Crosshair")] public int Mode;</c></item>
/// </list>
/// </summary>
/// <remarks>
/// C# can't combine <c>params</c> with <c>[CallerLineNumber]</c>, so there is one
/// constructor per option count (2–10). For more, pass an array.
/// </remarks>
public sealed class DropdownAttribute : ControlAttribute
{
    /// <summary>The listed options, or null when they come from an enum.</summary>
    public IReadOnlyList<string>? Options { get; }

    /// <summary>Options from the enum field's values.</summary>
    public DropdownAttribute([CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : base(line, file) { }

    /// <summary>A dropdown on an <c>int</c> member with these options (the saved value is the option text).</summary>
    public DropdownAttribute(string[] options, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "") : base(line, file)
        => Options = options;

    /// <summary>A dropdown on an <c>int</c> member with these options (the saved value is the option text).</summary>
    public DropdownAttribute(string option1, string option2, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
        : this([option1, option2], line, file) { }

    /// <summary>A dropdown on an <c>int</c> member with these options (the saved value is the option text).</summary>
    public DropdownAttribute(string option1, string option2, string option3, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
        : this([option1, option2, option3], line, file) { }

    /// <summary>A dropdown on an <c>int</c> member with these options (the saved value is the option text).</summary>
    public DropdownAttribute(string option1, string option2, string option3, string option4, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
        : this([option1, option2, option3, option4], line, file) { }

    /// <summary>A dropdown on an <c>int</c> member with these options (the saved value is the option text).</summary>
    public DropdownAttribute(string option1, string option2, string option3, string option4, string option5, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
        : this([option1, option2, option3, option4, option5], line, file) { }

    /// <summary>A dropdown on an <c>int</c> member with these options (the saved value is the option text).</summary>
    public DropdownAttribute(string option1, string option2, string option3, string option4, string option5, string option6, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
        : this([option1, option2, option3, option4, option5, option6], line, file) { }

    /// <summary>A dropdown on an <c>int</c> member with these options (the saved value is the option text).</summary>
    public DropdownAttribute(string option1, string option2, string option3, string option4, string option5, string option6, string option7, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
        : this([option1, option2, option3, option4, option5, option6, option7], line, file) { }

    /// <summary>A dropdown on an <c>int</c> member with these options (the saved value is the option text).</summary>
    public DropdownAttribute(string option1, string option2, string option3, string option4, string option5, string option6, string option7, string option8, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
        : this([option1, option2, option3, option4, option5, option6, option7, option8], line, file) { }

    /// <summary>A dropdown on an <c>int</c> member with these options (the saved value is the option text).</summary>
    public DropdownAttribute(string option1, string option2, string option3, string option4, string option5, string option6, string option7, string option8, string option9, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
        : this([option1, option2, option3, option4, option5, option6, option7, option8, option9], line, file) { }

    /// <summary>A dropdown on an <c>int</c> member with these options (the saved value is the option text).</summary>
    public DropdownAttribute(string option1, string option2, string option3, string option4, string option5, string option6, string option7, string option8, string option9, string option10, [CallerLineNumber] int line = 0, [CallerFilePath] string file = "")
        : this([option1, option2, option3, option4, option5, option6, option7, option8, option9, option10], line, file) { }

    /// <inheritdoc/>
    /// <summary>
    /// The name of a property, field or method on the same class that gives
    /// the items (any <c>IEnumerable&lt;string&gt;</c>). It is read again each time
    /// the dropdown opens. The member must be a string; it saves the item's text.
    /// <code>[Dropdown(ItemsFrom = nameof(Profiles))] public string Profile = "";
    /// public IEnumerable&lt;string&gt; Profiles =&gt; Directory.GetFiles("profiles");</code>
    /// </summary>
    public string? ItemsFrom { get; set; }

    /// <inheritdoc/>
    public override Control CreateControl(Type valueType, object owner)
    {
        if (string.IsNullOrWhiteSpace(ItemsFrom)) return CreateControl(valueType);
        if (Options is not null) throw new NotSupportedException("takes either a list of options or ItemsFrom, not both");
        RequireType(valueType, typeof(string));
        return new TextDropdownControl(ItemSource.Find(owner, ItemsFrom.Trim()));
    }

    /// <inheritdoc/>
    public override Control CreateControl(Type valueType)
    {
        var options = OptionsFor(valueType); // also checks the field type and the options
        if (valueType == typeof(int))
            return new DropdownControl(options);

        return Model.TypeOps.For(valueType).EnumDropdown(options, IsFlags(valueType));
    }

    /// <summary>The labels shown in the list, in order.</summary>
    internal IReadOnlyList<string> OptionsFor(Type valueType)
    {
        if (Options is null)
        {
            if (!valueType.IsEnum)
                throw new NotSupportedException(
                    $"needs an enum member, or a list of options for an int member, but it is {TypeNames.WithArticle(TypeNames.Friendly(valueType))}");
            if (IsFlags(valueType))
            {
                var flags = FlagValues(valueType);
                if (flags.Count == 0)
                    throw new NotSupportedException("needs a [Flags] enum with at least one single-bit value");
                return flags.Select(value => Labels.FromName(Enum.GetName(valueType, value)!)).ToList();
            }
            return Enum.GetNames(valueType).Select(Labels.FromName).ToList();
        }

        RequireType(valueType, typeof(int));
        if (Options.Count == 0)
            throw new NotSupportedException("needs at least one option");
        return Options;
    }

    private static bool IsFlags(Type type) => type.IsEnum && type.IsDefined(typeof(FlagsAttribute), false);

    /// <summary>The single-bit values of a [Flags] enum, in declaration order (None and combinations are left out).</summary>
    public static IReadOnlyList<object> FlagValues(Type enumType)
    {
        var result = new List<object>();
        foreach (var raw in Enum.GetValuesAsUnderlyingType(enumType))
            // Read the bit pattern so a signed value (e.g. a single high bit, or All = ~0) can't overflow.
            if (raw is not null && ulong.IsPow2(Bits(raw)))
                result.Add(Enum.ToObject(enumType, raw));
        return result;
    }

    /// <summary>The bit pattern of a boxed underlying enum value, widened to 64 bits without overflow.</summary>
    // Reinterpret each value within its own width (not sign-extended to 64 bits), so a single high bit
    // such as 1 << 31 stays a single bit and All = ~0 stays all-bits-set.
    internal static ulong Bits(object underlying) => underlying switch
    {
        sbyte v => unchecked((byte)v),
        byte v => v,
        short v => unchecked((ushort)v),
        ushort v => v,
        int v => unchecked((uint)v),
        uint v => v,
        long v => unchecked((ulong)v),
        ulong v => v,
        _ => 0UL,
    };

    /// <summary>An enum's values in declaration order, boxed as the enum (no enum array to make: Native AOT safe).</summary>
    internal static IEnumerable<object> EnumValues(Type enumType) =>
        Enum.GetValuesAsUnderlyingType(enumType).Cast<object>().Select(value => Enum.ToObject(enumType, value));
}
