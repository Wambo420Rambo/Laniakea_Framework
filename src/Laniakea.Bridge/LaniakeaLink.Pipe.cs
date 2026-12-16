using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;

namespace Laniakea.Bridge;

// The connection: connect, say hello, read until the menu goes, reconnect.
public sealed partial class LaniakeaLink
{
    private void Run()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeClientStream(".", _pipe, PipeDirection.InOut, PipeOptions.Asynchronous);
                _current = pipe;
                if (_stop.IsCancellationRequested) return;
                try
                {
                    pipe.Connect(RetryMilliseconds);
                }
                catch (TimeoutException)
                {
                    if (!_saidWaiting)
                    {
                        _saidWaiting = true;
                        Say($"Waiting for the menu: no bridge \"{_name}\" is open yet. The menu's OpenBridge name must be the same.");
                    }

                    throw;
                }

                Talk(pipe);
            }
            catch (InvalidDataException error)
            {
                // A line past LineFramer.MaxLineBytes: said once, then the usual reconnect.
                Warn("line:" + error.Message, $"The menu sent a line this link can't take ({error.Message}). " +
                    "The connection was dropped and is tried again; the menu's log names the setting.");
            }
            catch (Exception)
            {
                // No menu yet, or it went away (or Dispose closed the pipe): try again shortly.
            }

            Lose();
            _stop.Token.WaitHandle.WaitOne(RetryMilliseconds);
        }
    }

    // This process's id, read once (a Process object holds a handle until it is disposed).
    private static readonly int CurrentProcessId = ReadProcessId();

    private static int ReadProcessId()
    {
        using var process = Process.GetCurrentProcess();
        return process.Id;
    }

    private void Talk(NamedPipeClientStream pipe)
    {
        var lines = new LineFramer();
        var buffer = new byte[4096];
        var writer = new StreamWriter(pipe, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
        var hello = Wire.Line(Wire.Hello, Wire.Protocol.ToString(CultureInfo.InvariantCulture),
            CurrentProcessId.ToString(CultureInfo.InvariantCulture));
        writer.WriteLine(hello);
        Traffic("→", hello);

        using var talking = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        var sender = new Thread(() => Send(writer, talking.Token)) { IsBackground = true, Name = "bridge send" };
        sender.Start();
        try
        {
            // Bytes are framed into whole lines before decoding (UTF-8 safe); a line
            // over LineFramer.MaxLineBytes throws and the connection is dropped.
            int read;
            while (!_stop.IsCancellationRequested && (read = pipe.Read(buffer, 0, buffer.Length)) > 0)
            {
                lines.Append(buffer, read);
                while (lines.TryTake(out var line))
                {
                    Traffic("←", line);
                    if (!Receive(Wire.Split(line))) return; // refused: drop the connection, try again later
                }
            }
        }
        finally
        {
            talking.Cancel();
            sender.Join(RetryMilliseconds);
        }
    }

    private void Send(StreamWriter writer, CancellationToken token)
    {
        try
        {
            // Waits at most one heartbeat for outgoing lines; when nothing was sent for
            // that long, says "beat" itself. Independent of Poll: a paused game loop
            // (loading screen, minimized) must not look like a stalled client.
            _lastBeat = Environment.TickCount;
            while (!token.IsCancellationRequested)
            {
                var interval = (int)Heartbeat.TotalMilliseconds; // clamped to 50 ms..5 s
                if (_outgoing.TryTake(out var line, interval, token))
                {
                    writer.WriteLine(line);
                    Traffic("→", line);
                    _lastBeat = Environment.TickCount;
                }
                else if (_connected && Environment.TickCount - _lastBeat >= interval)
                {
                    writer.WriteLine(Wire.Line(Wire.Beat));
                    _lastBeat = Environment.TickCount;
                }
            }
        }
        catch (Exception)
        {
            // Cancelled, or the pipe broke: the reader notices too.
        }
    }

    // One line from the menu. False: the menu speaks another protocol, so the connection is dropped.
    private bool Receive(List<string> fields)
    {
        switch (fields.At(0))
        {
            case Wire.Hello:
                if (!Wire.TryVersion(fields.At(1), out var menuVersion))
                {
                    _problem = "The menu didn't start the bridge correctly. Restart the menu and game.";
                    Warn("bad-hello", "This link refused the menu: invalid bridge hello.");
                    return false;
                }
                if (!Wire.MatchesVersion(menuVersion))
                {
                    _problem = Wire.VersionMismatchMessage;
                    Warn("version:" + menuVersion, $"This link refused the menu: menu protocol {menuVersion}, game plugin expects protocol {Wire.Protocol}. " + _problem);
                    return false;
                }

                // "ready" is what turns the features on.
                _problem = null;
                break;
            case Wire.Ready:
                int count;
                lock (_gate)
                {
                    _warned.Clear();
                    count = _values.Count;
                }

                _connected = true;
                _saidWaiting = false;
                Say($"Connected to the menu's bridge \"{_name}\" ({count} settings).");
                _lastBeat = Environment.TickCount;
                Queue(CallbackKind.Lifecycle, () => Deliver(MenuConnected));
                if (_menuOpen) Queue(CallbackKind.Lifecycle, () => Deliver(MenuToggled, true));
                break;
            case Wire.Set:
                var (name, value) = (fields.At(1), fields.At(2));
                lock (_gate) _values[name] = value;
                if (_connected) QueueChanged(name, value);
                break;
            case Wire.Press:
                Action[] actions;
                lock (_gate) actions = _buttons.TryGetValue(fields.At(1), out var list) ? list.ToArray() : Array.Empty<Action>();
                if (actions.Length == 0) Unhandled(fields.At(1));
                foreach (var action in actions) QueuePress(action);
                break;
            case Wire.Menu:
                var open = fields.At(1) == Wire.Open;
                var changed = open != _menuOpen;
                _menuOpen = open;
                if (_connected && changed) Queue(CallbackKind.Lifecycle, () => Deliver(MenuToggled, open));
                break;
            case Wire.Refused:
                var (refused, reason) = (fields.At(1), fields.At(2));
                Warn("no:" + refused, $"Set(\"{refused}\"): the menu refused it: {reason}.");
                break;
            case Wire.Error:
                _problem = fields.At(1);
                Warn("refused:" + _problem, "The menu refused the connection: " + _problem);
                return false;
        }

        return true;
    }
}
