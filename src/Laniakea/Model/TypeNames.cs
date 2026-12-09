namespace Laniakea.Model;

/// <summary>Type names as they are written in C#, for error messages.</summary>
internal static class TypeNames
{
    /// <summary>"a float", "an int", "an Int32 or a float".</summary>
    public static string WithArticle(string name) =>
        ("aeiouAEIOU".Contains(name[0]) ? "an " : "a ") + name;

    public static string Friendly(Type type)
    {
        if (Nullable.GetUnderlyingType(type) is { } inner) return Friendly(inner) + "?";
        if (type.IsEnum) return type.Name; // before the type code, which is the enum's underlying int
        if (type.IsGenericType) // List<string>
            return type.Name[..type.Name.IndexOf('`')] + "<" + string.Join(", ", type.GetGenericArguments().Select(Friendly)) + ">";
        return Type.GetTypeCode(type) switch
        {
            TypeCode.Boolean => "bool",
            TypeCode.Int32 => "int",
            TypeCode.Single => "float",
            TypeCode.Double => "double",
            TypeCode.String => "string",
            _ => type.Name,
        };
    }
}
