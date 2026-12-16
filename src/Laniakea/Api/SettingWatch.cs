using System.Linq.Expressions;
using System.Reflection;

namespace Laniakea;

/// <summary>Turns <c>s =&gt; s.Fov</c> into "Fov" for <see cref="LaniakeaApp{TSettings}.Watch"/>.</summary>
internal static class SettingWatch
{
    public static string MemberName<TSettings, TValue>(Expression<Func<TSettings, TValue>> setting)
    {
        var body = setting.Body is UnaryExpression { NodeType: ExpressionType.Convert } convert ? convert.Operand : setting.Body;
        // s => s.Fov is "Fov"; s => s.Aim.Fov (a nested settings card) is "Aim.Fov".
        var name = "";
        while (body is MemberExpression member)
        {
            name = name.Length == 0 ? member.Member.Name : member.Member.Name + "." + name;
            if (member.Expression is ParameterExpression) return name;
            body = member.Expression;
        }
        throw new ArgumentException($"Needs a setting of the settings object, like s => s.Fov, not {setting}.", nameof(setting));
    }

    // Typed selectors carry identities: a hidden member can share its path with a base member.
    public static (string Name, MemberInfo[] Members) Path<TSettings, TValue>(Expression<Func<TSettings, TValue>> setting)
    {
        Expression? body = setting.Body is UnaryExpression { NodeType: ExpressionType.Convert } convert
            ? convert.Operand : setting.Body;
        if (body is MemberExpression leaf && ReferenceEquals(leaf.Expression, setting.Parameters[0]))
            return (leaf.Member.Name, [leaf.Member]);

        var members = new List<MemberInfo>();
        while (body is MemberExpression member)
        {
            members.Add(member.Member);
            body = member.Expression;
            // A reference cast can explicitly choose the base member of the same settings object.
            while (body is UnaryExpression { NodeType: ExpressionType.Convert, Method: null } cast &&
                !cast.Type.IsValueType && !cast.Operand.Type.IsValueType)
                body = cast.Operand;
        }

        if (members.Count == 0 || !ReferenceEquals(body, setting.Parameters[0]))
            throw new ArgumentException($"Needs a setting of the settings object, like s => s.Fov, not {setting}.", nameof(setting));

        var name = string.Join(".", Enumerable.Reverse(members).Select(member => member.Name));
        return (name, members.ToArray());
    }

    /// <summary>Runs an action once when disposed.</summary>
    public sealed class Subscription(Action stop) : IDisposable
    {
        private Action? _stop = stop;

        public void Dispose() => Interlocked.Exchange(ref _stop, null)?.Invoke();
    }
}
