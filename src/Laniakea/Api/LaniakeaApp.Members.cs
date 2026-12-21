using System.Globalization;
using Laniakea.Model;

namespace Laniakea;

// The non-generic app surface: settings by member name, for ILaniakeaAware settings.
public sealed partial class LaniakeaApp<TSettings>
{
    /// <summary>
    /// Changes one setting by its member name, without the settings type:
    /// <c>app.Set("Fov", 60f)</c> or <c>app.Set("Aim.Smooth", true)</c> for a
    /// nested settings card. Same rules as <see cref="Set(Action{TSettings})"/>:
    /// kept in range, reported as <see cref="ChangeReason.Code"/>, then saved. A display row that isn't
    /// saved (a <c>[Progress]</c> field) is only written: it isn't reported, kept in history or saved.
    /// </summary>
    /// <exception cref="ArgumentException">Not an editable member of the menu, or the value doesn't fit its type.</exception>
    public void Set(string member, object? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(member);
        var rows = Writable(member, RowsFor(member), nameof(member));
        var binding = rows[0].Member!;
        var converted = Coerce(binding.Type, value);
        OnMenuThreadLatest(rows[0], () =>
        {
            binding.Set(converted);
            foreach (var row in rows)
                if (row.Control.Saved) row.Control.Sanitize(row.Member!);
            Setup.Changes.CheckAndSettle(ChangeReason.Code, rows);
        });
    }

    /// <summary>
    /// Calls <paramref name="handler"/> with the new value each time the named
    /// setting changes. The member-name form of
    /// <see cref="Watch{TValue}(System.Linq.Expressions.Expression{Func{TSettings, TValue}}, Action{TValue})"/>.
    /// Dispose the result to stop.
    /// </summary>
    /// <exception cref="ArgumentException">Not a saved row in the menu.</exception>
    public IDisposable Watch(string member, Action<object?> handler)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(member);
        ArgumentNullException.ThrowIfNull(handler);
        if (!Setup.Model.RowsOf(member).Any(row => row.Saved && row.Store == Rows.UserStore))
            throw new ArgumentException($"{member} isn't a saved row in the menu, so it never changes through it.", nameof(member));

        Action<SettingChange> listener = change =>
        {
            if (change.Name == member) handler(change.NewValue);
        };
        Changed += listener;
        return new SettingWatch.Subscription(() => Changed -= listener);
    }

    private IReadOnlyList<Row> RowsFor(string member)
    {
        var rows = Setup.Model.RowsOf(member);
        if (rows.Count == 0)
            throw new ArgumentException($"{member} isn't a row in the menu: use Set(s => ...) for other members.", nameof(member));
        return rows;
    }

    // A row the menu can't write (a get-only [Label] or [Progress], a readonly field) is an argument error
    // up front, as documented, not an exception later inside the queued change.
    internal static IReadOnlyList<Row> Writable(string name, IReadOnlyList<Row> rows, string parameter) =>
        rows.Count > 0 && rows[0].Member!.Problem is { } problem
            ? throw new ArgumentException($"{name} {problem}, so it can't be set.", parameter)
            : rows;

    private static object? Coerce(Type type, object? value)
    {
        if (value is null)
        {
            if (type.IsValueType && Nullable.GetUnderlyingType(type) is null)
                throw new ArgumentException($"{type.Name} can't be null.", nameof(value));
            return null;
        }

        if (type.IsInstanceOfType(value)) return value;
        type = Nullable.GetUnderlyingType(type) ?? type; // 1 into a float?: convert to float, boxed it is a float? too
        if (type.IsInstanceOfType(value)) return value;
        try
        {
            if (type.IsEnum)
                return value is string text ? Enum.Parse(type, text, ignoreCase: true) : Enum.ToObject(type, value);
            if (value is IConvertible)
                return System.Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
        }
        catch (Exception error) when (error is InvalidCastException or FormatException or OverflowException or ArgumentException)
        {
            throw new ArgumentException($"Can't use {value} as {type.Name}.", nameof(value), error);
        }

        throw new ArgumentException($"Can't use {value.GetType().Name} as {type.Name}.", nameof(value));
    }
}
