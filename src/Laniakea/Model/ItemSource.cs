namespace Laniakea.Model;

/// <summary>Finds the member <c>ItemsFrom</c> names and wraps it as a function.</summary>
internal static class ItemSource
{
    public static Func<IEnumerable<string>> Find(object owner, string name)
    {
        var type = owner.GetType();
        var wanted = typeof(IEnumerable<string>);
        var property = Shapes.Find(type, name, m => m.Kind == MemberKind.Property);
        if (property is not null && property.CanRead && wanted.IsAssignableFrom(property.ValueType))
            return () => (IEnumerable<string>?)property.GetValue(property.IsStatic ? null : owner) ?? [];
        var field = Shapes.Find(type, name, m => m.Kind == MemberKind.Field);
        if (field is not null && wanted.IsAssignableFrom(field.ValueType))
            return () => (IEnumerable<string>?)field.GetValue(field.IsStatic ? null : owner) ?? [];
        var method = Shapes.Find(type, name, m => m.CanCall && m.Parameters.Count == 0 && wanted.IsAssignableFrom(m.ValueType));
        if (method is not null)
            return () => (IEnumerable<string>?)method.Call(method.IsStatic ? null : owner) ?? [];
        throw new NotSupportedException(
            $"ItemsFrom = \"{name}\", but {type.Name} has no property, field or method {name} that gives strings (IEnumerable<string>)");
    }
}
