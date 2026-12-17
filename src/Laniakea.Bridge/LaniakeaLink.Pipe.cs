using System;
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
                using var pipe = OpenPipe();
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
                catch (UnauthorizedAccessException error)
                {
                    // The menu's pipe only admits programs of the same Windows user at the same
                    // integrity level: a menu started as administrator refuses a normal game.
                    _problem = "Windows refused access to the menu's bridge. Start the game and the menu the same way: both as administrator, or both without.";
                    Warn("connect:access", _problem + " (" + error.Message + ")");
                    throw;
                }
                catch (IOException error)
                {
                    _problem = $"Connecting to the menu's bridge \"{_name}\" failed: {error.Message}";
                    Warn("connect:io:" + error.HResult.ToString(CultureInfo.InvariantCulture),
                        _problem + " Trying again every second.");
                    throw;
                }

                if (IsOwnServer(pipe)) Talk(pipe);
                else
                {
                    _problem = "The menu bridge owner could not be verified. Start the menu under the same Windows account as the game.";
                    Warn("connect:owner", _problem);
                }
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

    private const int StartupTimeoutMilliseconds = 10_000;
    private enum StartupPhase { Hello, Settings, Ready }

    private void Talk(NamedPipeClientStream pipe)
    {
        var lines = new LineFramer();
        var buffer = new byte[4096];
        var writer = new StreamWriter(pipe, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
        var hello = Wire.Line(Wire.Hello, Wire.Protocol.ToString(CultureInfo.InvariantCulture),
            CurrentProcessId.ToString(CultureInfo.InvariantCulture), Wire.MinProtocol.ToString(CultureInfo.InvariantCulture));
        writer.WriteLine(hello);
        Traffic("→", hello);

        using var talking = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        var session = new Session();
        var token = talking.Token;
        var sender = new Thread(() => Send(writer, session, token)) { IsBackground = true, Name = "bridge send" };
        sender.Start();
        try
        {
            // Bytes are framed into whole lines before decoding (UTF-8 safe); a line
            // over LineFramer.MaxLineBytes throws and the connection is dropped.
            using var startup = CancellationTokenSource.CreateLinkedTokenSource(talking.Token);
            startup.CancelAfter(StartupTimeoutMilliseconds);
            var phase = StartupPhase.Hello;
            while (!_stop.IsCancellationRequested)
            {
                int read;
                try
                {
                    // Always a cancellable read: Dispose cancels it even where closing the
                    // handle doesn't end a blocked synchronous read (some Mono builds).
                    read = pipe.ReadAsync(buffer, 0, buffer.Length, phase == StartupPhase.Ready ? token : startup.Token)
                        .GetAwaiter().GetResult();
                }
                catch (OperationCanceledException) when (startup.IsCancellationRequested && !talking.IsCancellationRequested)
                {
                    _problem = "The menu did not finish bridge startup. Restart the menu and game.";
                    Warn("startup-timeout", _problem);
                    return;
                }
                if (read == 0) break;
                lines.Append(buffer, read);
                while (lines.TryTake(out var line))
                {
                    Traffic("←", line);
                    if (!Receive(Wire.Split(line), ref phase, session)) return; // refused: drop the connection, try again later
                }
            }
        }
        finally
        {
            Lose();
            talking.Cancel();
            pipe.Dispose(); // A synchronous write can be blocked even after cancellation.
            sender.Join(RetryMilliseconds);
            // No producer can enqueue after Lose cleared the ready session under _gate.
            if (!sender.IsAlive) session.Outgoing.Dispose();
        }
    }

    private void Send(StreamWriter writer, Session session, CancellationToken token)
    {
        try
        {
            // Waits at most one heartbeat for outgoing lines; when nothing was sent for
            // that long, says "beat" itself. Independent of Poll: a paused game loop
            // (loading screen, minimized) must not look like a stalled client.
            var lastBeat = Environment.TickCount;
            while (!token.IsCancellationRequested)
            {
                var interval = (int)Heartbeat.TotalMilliseconds; // clamped to 50 ms..5 s
                if (session.Outgoing.TryTake(out var line, interval, token))
                {
                    writer.WriteLine(line);
                    Traffic("→", line);
                    lastBeat = Environment.TickCount;
                }
                else if (ReferenceEquals(_readySession, session) && Environment.TickCount - lastBeat >= interval)
                {
                    writer.WriteLine(Wire.Line(Wire.Beat));
                    lastBeat = Environment.TickCount;
                }
            }
        }
        catch (Exception)
        {
            // Cancelled, or the pipe broke: the reader notices too.
        }
    }
}
