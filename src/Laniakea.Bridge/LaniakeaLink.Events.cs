using System;

namespace Laniakea.Bridge;

// Resolve subscribers at Poll time. An exception in one plugin must not
// consume an event destined for a second subscriber on the same link.
public sealed partial class LaniakeaLink
{
    private void Deliver(Action? listeners)
    {
        if (listeners == null) return;
        foreach (Action listener in listeners.GetInvocationList()) RunCallback(listener);
    }

    private void Deliver<T>(Action<T>? listeners, T value)
    {
        if (listeners == null) return;
        foreach (Action<T> listener in listeners.GetInvocationList())
        {
            try { listener(value); }
            catch (Exception error) { ReportFailure(error); }
        }
    }

    private void DeliverChanged(string name, string value)
    {
        var listeners = Changed;
        if (listeners == null) return;
        foreach (Action<string, string> listener in listeners.GetInvocationList())
        {
            try { listener(name, value); }
            catch (Exception error) { ReportFailure(error); }
        }
    }

    private void ReportFailure(Exception error)
    {
        var listeners = CallbackFailed;
        if (listeners == null) return;
        foreach (Action<Exception> listener in listeners.GetInvocationList())
        {
            try { listener(error); }
            catch (Exception) { /* Never recursively report a broken error listener. */ }
        }
    }
}
