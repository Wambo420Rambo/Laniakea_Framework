using Laniakea.Host;

namespace Laniakea;

// Lifecycle handlers are called one by one: one that throws is reported and the rest still run.
public sealed partial class LaniakeaApp<TSettings>
{
    /// <summary>
    /// Raised for every error Laniakea UI reports: one that closes the menu
    /// (<see cref="LaniakeaError.Fatal"/>), and one in your own code that the menu
    /// caught (a handler, <c>OnDraw</c>, a panel; at most once every 5 seconds
    /// for the same place). Raised on the thread where the error happened, after
    /// <c>error.log</c> was written and before any message box. Use it to
    /// show errors yourself, for example with <see cref="ErrorDialog.Never"/>
    /// or inside a game (<see cref="Attach"/>). A final settings-save failure is
    /// reported on a background thread after <see cref="Closed"/>. A handler that throws is ignored.
    /// </summary>
    public event Action<LaniakeaError>? ErrorReported
    {
        add => _errors.Reported += value;
        remove => _errors.Reported -= value;
    }

    private void RaiseEach(string where, Action? handlers)
    {
        if (handlers is null) return;
        foreach (var handler in Delegate.EnumerateInvocationList(handlers))
        {
            try
            {
                handler();
            }
            catch (Exception error)
            {
                Faults.Report(Setup.Context.Faults, where, error);
            }
        }
    }

    private bool RaiseEach<T>(string where, Action<T>? handlers, T argument)
    {
        var success = true;
        foreach (var handler in Delegate.EnumerateInvocationList(handlers))
        {
            try { handler(argument); }
            catch (Exception error)
            {
                success = false;
                Faults.Report(Setup.Context.Faults, where, error);
            }
        }
        return success;
    }
}
