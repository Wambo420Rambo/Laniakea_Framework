using System.Linq.Expressions;
using System.Reflection;

namespace Laniakea.Model;

/// <summary>Compiles a field or property into typed get and set delegates, once per member binding.</summary>
internal static class Accessors
{
    public static Func<object, T> Getter<T>(FieldInfo? field, PropertyInfo? property)
    {
        var target = Expression.Parameter(typeof(object), "target");
        var owner = Expression.Convert(target, (field?.DeclaringType ?? property!.DeclaringType)!);
        Expression read = field is not null ? Expression.Field(owner, field) : Expression.Property(owner, property!);
        return Expression.Lambda<Func<object, T>>(read, target).Compile();
    }

    public static Action<object, T> Setter<T>(FieldInfo? field, PropertyInfo? property)
    {
        var target = Expression.Parameter(typeof(object), "target");
        var value = Expression.Parameter(typeof(T), "value");
        var declaring = (field?.DeclaringType ?? property!.DeclaringType)!;
        if (declaring.IsValueType || field is { IsInitOnly: true })
        {
            // Can't assign through a boxed struct or to a readonly field in an expression: fall back to reflection.
            return field is not null
                ? (t, v) => field.SetValue(t, v)
                : (t, v) => property!.SetValue(t, v);
        }

        var owner = Expression.Convert(target, declaring);
        Expression member = field is not null ? Expression.Field(owner, field) : Expression.Property(owner, property!);
        return Expression.Lambda<Action<object, T>>(Expression.Assign(member, value), target, value).Compile();
    }
}
