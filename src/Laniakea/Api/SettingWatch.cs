using System.Linq.Expressions;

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

    /// <summary>Runs an action once when disposed.</summary>
    public sealed class Subscription(Action stop) : IDisposable
    {
        private Action? _stop = stop;

        public void Dispose() => Interlocked.Exchange(ref _stop, null)?.Invoke();
    }
}
