using System.Collections.Concurrent;
using Laniakea.Builtin;
using Laniakea.Host;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea;

// Reading and changing settings from your code.
public sealed partial class LaniakeaApp<TSettings>
{
    /// <summary>
    /// Calls <paramref name="handler"/> with the new value each time that one
    /// setting changes, whatever changed it. Runs on the menu's thread, like
    /// <see cref="Changed"/>. Dispose the result to stop.
    /// <code>menu.Watch(s =&gt; s.GodMode, on =&gt; LaniakeaMenu.Notify(on ? "God mode" : "Mortal"));</code>
    /// </summary>
    /// <exception cref="ArgumentException">Not a saved row in the menu, or its value cannot be passed to the handler without conversion.</exception>
    public IDisposable Watch<TValue>(System.Linq.Expressions.Expression<Func<TSettings, TValue>> setting, Action<TValue> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var (name, rows) = SelectedRows(setting);
        var saved = SavedRow(name, rows);

        var type = saved.Member!.Type;
        if (!typeof(TValue).IsAssignableFrom(type))
            throw new ArgumentException($"{name} is {TypeNames.WithArticle(TypeNames.Friendly(type))}, not {TypeNames.Friendly(typeof(TValue))}.", nameof(setting));

        return WatchRow(saved, handler);
    }

    private static Row SavedRow(string name, IReadOnlyList<Row> rows) =>
        rows.FirstOrDefault(row => row.Saved && row.Store == Model.Rows.UserStore)
            ?? throw new ArgumentException($"{name} isn't a saved row in the menu, so it never changes through it.", "setting");

    private IDisposable WatchRow<TValue>(Row saved, Action<TValue> handler)
    {
        Action<SettingChange> listener = change =>
        {
            if (ReferenceEquals(change.Row, saved)) handler((TValue)change.NewValue!);
        };
        Changed += listener;
        return new SettingWatch.Subscription(() => Changed -= listener);
    }

    /// <summary>
    /// Changes settings from your code. While the menu runs, <paramref name="change"/>
    /// runs on its thread between frames, so it never races the user. Sliders
    /// are put back in range, <see cref="Changed"/> fires with
    /// <see cref="ChangeReason.Code"/>, and the settings are saved.
    /// Every row is checked afterwards, so for a value you change every frame use
    /// <see cref="Set{TValue}"/> or <see cref="Setting{TValue}"/>; more than 120
    /// calls in a second write one WARN line to the log.
    /// </summary>
    public void Set(Action<TSettings> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        WarnIfSetEveryFrame();
        void Apply()
        {
            change(Settings);
            foreach (var row in Setup.Model.AllRows)
                if (row.Member is not null && row.Control.Saved && !row.Member.IsMethod)
                    row.Control.Sanitize(row.Member);
            Setup.Changes.CheckAndSettle(ChangeReason.Code);
        }

        OnMenuThread(Apply);
    }

    /// <summary>
    /// Changes one setting from your code: like <see cref="Set(Action{TSettings})"/>,
    /// but only that setting is checked for the change, so it stays cheap when
    /// called every frame from a game loop on a big menu. While a change waits for the
    /// menu thread, a newer one to the same setting replaces it (the newest value wins,
    /// and <see cref="Changed"/> fires once for it).
    /// <code>menu.Set(s =&gt; s.Fov, 60);
    /// menu.Set(s =&gt; s.Aim.Smooth, true); // a nested settings card</code>
    /// </summary>
    /// <exception cref="ArgumentException">Not a member of the settings object, or not a row in the menu.</exception>
    public void Set<TValue>(System.Linq.Expressions.Expression<Func<TSettings, TValue>> setting, TValue value)
    {
        var (name, rows) = SelectedRows(setting);
        if (rows.Count == 0)
            throw new ArgumentException($"{name} isn't a row in the menu: use Set(s => ...) for other members.", nameof(setting));

        if (rows[0].Member!.Type != typeof(TValue))
            throw new ArgumentException($"{name} must be selected without a value conversion.", nameof(setting));

        OnMenuThreadLatest(rows[0], () =>
        {
            rows[0].Member!.Set(value);
            foreach (var row in rows)
                if (row.Control.Saved) row.Control.Sanitize(row.Member!);
            Setup.Changes.CheckAndSettle(ChangeReason.Code, rows);
        });
    }

    // Set(Action) checks every row for a change, so calling it every frame on a
    // big menu costs a lot. Said once in the log, with the cheap form to use.
    private readonly Lock _setRate = new();
    private long _setSecond;
    private int _setCount;
    private bool _setWarned;
    internal const int SetPerSecondHint = 120;

    private void WarnIfSetEveryFrame()
    {
        var count = 0;
        lock (_setRate)
        {
            if (_setWarned) return;
            var second = Environment.TickCount64 / 1000;
            if (second != _setSecond) (_setSecond, _setCount) = (second, 0);
            if (++_setCount <= SetPerSecondHint) return;
            _setWarned = true;
            count = _setCount;
        }

        Log.Warn($"Set(s => ...) was called more than {count - 1} times in a second. It checks every setting each time: " +
                 "for a value you change every frame, use Set(s => s.Name, value) or Setting(s => s.Name).Set(value).");
    }

    // Runs a change between frames while the menu runs (else at once), then saves it.
    private void OnMenuThread(Action change)
    {
        void Apply()
        {
            var before = Setup.Changes.Version;
            change();
            if (_life.IsClosed) return;
            if (Setup.Changes.Version != before) _file.MarkChanged(Environment.TickCount64);
            else _file.EnsureInitialSave(Environment.TickCount64);
        }

        // Queued only while Finish will still drain the queue. Otherwise (not
        // started, or closing) it is applied right here, on this thread, never
        // at the same time as Finish's own drain and save (AppLifecycle.LateGate).
        if (_life.TryQueue(Apply)) return;
        lock (_life.LateGate)
        {
            // Begin may have claimed the menu while this caller waited.
            if (_life.TryQueue(Apply)) return;
            Apply();
            // Accepted work may still save during OnClose. After definitive
            // close it is local only: a new app can now own the same file.
            if (_life.Drained && !_life.IsClosed && _startupBaselineLoaded) _file.Flush();
        }
    }

    // Runtime appearance and navigation state that is not saved: applied on
    // the menu thread while it runs, otherwise under LateGate so it never
    // overlaps Finish's final save.
    private void OnMenuThreadState(Action change)
    {
        if (_life.TryQueue(change)) return;
        lock (_life.LateGate)
        {
            if (_life.TryQueue(change)) return;
            change();
        }
    }

    /// <summary>True when the settings class has the public parameterless constructor <see cref="Snapshot"/> needs.</summary>
    public bool CanSnapshot => Setup.Changes.CanSnapshot;

    /// <summary>
    /// A copy of every setting in the menu, taken between frames, so the values
    /// belong together. Safe from any thread; the same copy comes back until
    /// something changes. Needs a public parameterless constructor on the settings class.
    /// Treat it as read-only: it is shared, so writing to it changes what every
    /// later caller gets. Use <see cref="Set"/> to change settings.
    /// </summary>
    /// <exception cref="InvalidOperationException">The settings class has no public parameterless constructor.</exception>
    public TSettings Snapshot()
    {
        if (IsRunning) return (TSettings)Setup.Changes.Snapshot();
        lock (_life.LateGate)
        {
            if (!IsRunning) Setup.Changes.RefreshSnapshot();
            return (TSettings)Setup.Changes.Snapshot();
        }
    }

    object ILaniakeaApp.Snapshot() => Snapshot();

    /// <summary>
    /// A value saved in the settings file without a field in the settings class
    /// (the file's <c>values</c> section), for immediate widgets and code pages.
    /// The same key always gives the same object. Saved values are read from
    /// the file when the menu starts; until then <see cref="Saved{T}.Value"/> is the default.
    /// </summary>
    /// <exception cref="InvalidOperationException">The key is already used for a value of another type.</exception>
    public Saved<T> Saved<T>(string key, T defaultValue) => _file.Values.Get(key, defaultValue);
}
