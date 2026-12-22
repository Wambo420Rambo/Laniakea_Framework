using System;

namespace Laniakea.Bridge;

// Checking, formatting and queueing game-to-menu messages.
public sealed partial class LaniakeaLink
{
    // User getters, enumerators and ToString implementations run on the calling
    // thread. A broken or oversized value must not escape to the game or enter
    // the outgoing queue, and formatting must not hold the connection lock.
    private void SendValue(Session session, string command, string name, object? value, string call, string? latestKey = null)
    {
        string line;
        try
        {
            if (!Wire.TryBoundedLine(command, name, Values.Format(value), out line, out var bytes))
            {
                WarnTooLong(call, name, bytes);
                return;
            }
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            var cause = error.GetBaseException();
            Warn("format:" + call + ":" + name,
                $"{call}(\"{name}\"): the value could not be formatted, so it isn't sent ({cause.GetType().Name}: {LineFramer.Preview(cause.Message)}).");
            return;
        }

        Send(session, line, call, name, latestKey);
    }

    private bool CheckName(string name, string call)
    {
        if (LineFramer.ValidName(name)) return true;
        Warn("invalid-name:" + call, call + ": a bridge setting name is empty or too long.");
        return false;
    }

    // One line for the menu, unless it is longer than the menu takes. The warning's
    // texts are built only when there is something to warn about.
    private void Send(Session session, string line, string call, string? name, string? latestKey = null)
    {
        if (LineFramer.TooLong(line) is var bytes and > 0)
        {
            WarnTooLong(call, name, bytes);
            return;
        }

        lock (_gate)
        {
            if (!ReferenceEquals(_readySession, session) || session.Outgoing.TryAdd(line, latestKey)) return;
        }

        QueueFull();
    }

    private void WarnTooLong(string call, string? name, int bytes)
    {
        var key = name is null ? "too-long:" + call : "too-long:" + call + ":" + name;
        Warn(key, $"{(name is null ? call : call + "(\"" + name + "\")")}: the text is at least {bytes / 1024} KB, more than the bridge's {LineFramer.MaxLineBytes / 1024} KB line limit, so it isn't sent.");
    }
}
