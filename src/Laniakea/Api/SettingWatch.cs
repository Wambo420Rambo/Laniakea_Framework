using System.Linq.Expressions;
using System.Reflection;

namespace Laniakea;

/// <summary>Resolves the member path in a typed settings selector and manages watch subscriptions.</summary>
internal static class SettingWatch
{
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
