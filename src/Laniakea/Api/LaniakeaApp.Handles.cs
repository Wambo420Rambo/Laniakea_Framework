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
        var (name, rows) = SelectedRows(setting);
        if (rows.Count == 0)
            throw new ArgumentException($"{name} isn't a row in the menu: use Set(s => ...) for other members.", nameof(setting));
        var type = rows[0].Member!.Type;
        if (type != typeof(TValue))
            throw new ArgumentException($"{name} is {TypeNames.WithArticle(TypeNames.Friendly(type))}, not {TypeNames.Friendly(typeof(TValue))}.", nameof(setting));
        return new Setting<TValue>(rows, change => OnMenuThreadLatest(rows[0], change), Setup.Changes, handler => WatchRow(SavedRow(name, rows), handler));
    }

    private (string Name, IReadOnlyList<Row> Rows) SelectedRows<TValue>(Expression<Func<TSettings, TValue>> setting)
    {
        var (name, members) = SettingWatch.Path(setting);
        var rows = Setup.Model.RowsOf(name);
        if (rows.Count == 0 || (rows.Count == 1 && rows[0].Member!.Matches(members)))
            return (name, rows);

        List<Row> selected = [];
        foreach (var row in rows)
            if (row.Member!.Matches(members)) selected.Add(row);

        // A real declaration always wins over a dispatch alias, notably when
        // independently annotated base and derived properties have separate rows.
        if (selected.Count == 0)
        {
            foreach (var row in rows)
                if (row.Member!.Matches(members, aliases: true)) selected.Add(row);
        }
        if (selected.Count == 0)
        {
            foreach (var row in rows)
                if (row.Member!.Matches(members, aliases: true, variants: true)) selected.Add(row);
            if (selected.Count > 1)
                throw new ArgumentException($"{name} matches multiple rows through a covariant interface selector.", nameof(setting));
        }
        return (name, selected);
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
        var (name, rows) = SelectedRows(setting);
        if (rows.Count == 0)
            throw new ArgumentException($"{name} isn't a row in the menu.", nameof(setting));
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
