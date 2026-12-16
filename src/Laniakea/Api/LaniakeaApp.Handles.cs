using System.Linq.Expressions;
using Laniakea.Host;
using Laniakea.Model;

namespace Laniakea;

// Typed access to one setting, and conditions written as code.
public sealed partial class LaniakeaApp<TSettings>
{
    /// <summary>
    /// A handle to one setting: read it, change it and watch it without the
    /// lookup <c>Set(s =&gt; s.Fov, …)</c> does on every call. Get it once and keep it.
    /// <code>var fov = menu.Setting(s =&gt; s.Fov);
    /// fov.Set(60);</code>
    /// </summary>
    /// <exception cref="ArgumentException">Not a row in the menu, or <typeparamref name="TValue"/> isn't the member's own type.</exception>
    public Setting<TValue> Setting<TValue>(Expression<Func<TSettings, TValue>> setting)
    {
        var name = SettingWatch.MemberName(setting);
        var rows = RowsFor(name);
        var type = rows[0].Member!.Type;
        if (type != typeof(TValue))
            throw new ArgumentException($"{name} is {TypeNames.WithArticle(TypeNames.Friendly(type))}, not {TypeNames.Friendly(typeof(TValue))}.", nameof(setting));
        return new Setting<TValue>(rows, OnMenuThread, Setup.Changes, (member, handler, done) => done(Watch(member, handler)));
    }

    /// <summary>
    /// Shows the row of <paramref name="setting"/> only while <paramref name="condition"/>
    /// is true. Unlike the <c>ShowIf</c> attribute property, the condition can be anything:
    /// <code>menu.ShowIf(s =&gt; s.Range, s =&gt; s.Esp &amp;&amp; s.Mode == Mode.Far);</code>
    /// It runs on the menu's thread every frame the row could show, so keep it quick.
    /// With a <c>ShowIf</c> on the attribute too, both must be true. One that throws
    /// is reported like an error in a handler, and the row shows.
    /// </summary>
    /// <exception cref="ArgumentException">Not a row in the menu.</exception>
    public void ShowIf<TValue>(Expression<Func<TSettings, TValue>> setting, Func<TSettings, bool> condition) =>
        AddCondition(setting, condition, "ShowIf", (row, test) => row.ShowIf = Condition.Both(row.ShowIf, test));

    /// <summary>
    /// Like <see cref="ShowIf{TValue}"/>, but the row stays visible, dimmed and locked,
    /// while <paramref name="condition"/> is false.
    /// </summary>
    /// <exception cref="ArgumentException">Not a row in the menu.</exception>
    public void EnableIf<TValue>(Expression<Func<TSettings, TValue>> setting, Func<TSettings, bool> condition) =>
        AddCondition(setting, condition, "EnableIf", (row, test) => row.EnableIf = Condition.Both(row.EnableIf, test));

    private void AddCondition<TValue>(Expression<Func<TSettings, TValue>> setting, Func<TSettings, bool> condition, string kind,
        Action<Row, Condition> add)
    {
        ArgumentNullException.ThrowIfNull(condition);
        var name = SettingWatch.MemberName(setting);
        var rows = RowsFor(name);
        var faults = Setup.Context.Faults;
        var where = $"{kind}({name})";
        var test = new Condition(() =>
        {
            try
            {
                return condition(Settings);
            }
            catch (Exception error)
            {
                Faults.Report(faults, where, error);
                return kind == "ShowIf"; // Keep visibility on error, keep an unsafe action disabled.
            }
        });
        // Rows are read on the menu thread: the new condition takes effect between frames.
        OnMenuThread(() =>
        {
            foreach (var row in rows) add(row, test);
        });
    }
}
