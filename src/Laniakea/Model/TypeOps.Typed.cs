using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Laniakea.Controls;
using Laniakea.Lists;
using Laniakea.Persistence;
using Laniakea.Rendering;

namespace Laniakea.Model;

/// <summary>The operations for one value type, written once as ordinary generic code.</summary>
internal class TypeOps<T> : TypeOps
{
    internal static readonly TypeOps<T> Shared = new();

    public override Type Type => typeof(T);
    public override ChangeSlot Slot(MemberBinding member) => new ChangeSlot.ValueSlot<T>(member);
    public override Control SavedOnly() => new SavedOnlyControl<T>();

    public override Func<MemberBinding, string> Label(string? format)
    {
        var cache = new TextCache<T>(value => LabelControl.Text(value, format));
        return member => cache.Get(member.Get<T>());
    }

    public override Control EnumDropdown(IReadOnlyList<string> options, bool flags) =>
        flags ? new FlagsDropdownControl<T>(options) : new EnumDropdownControl<T>(options);

    public override JsonTypeInfo? Json(JsonSerializerOptions options) => ValueJson.Metadata<T>(options);

    public override JsonConverter? EnumConverter() => typeof(T).IsEnum ? new EnumNameConverter<T>() : null;

    public override bool TryParse(string text, out object? value)
    {
        var ok = Bridge.BridgeText.TryParse(text, out T typed);
        value = typed;
        return ok;
    }
}
