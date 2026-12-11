using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using Laniakea.Bridge;

namespace Laniakea.Bridge.FrameworkTests;

/// <summary>
/// The menu's end of the pipe, as small as the protocol allows: waits for one
/// game, answers its hello with the given settings and ready, and records what
/// the game sends. <see cref="Send"/> writes more lines; <see cref="Dispose"/> hangs up.
/// </summary>
internal sealed class FakeMenu : IDisposable
{
    private readonly NamedPipeServerStream _pipe;
    private readonly Thread _thread;
    private StreamWriter? _writer;
    private readonly object _gate = new object();

    public FakeMenu(string name, params (string Name, string Value)[] settings)
    {
        _pipe = new NamedPipeServerStream(Wire.PipeName(name), PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        _thread = new Thread(() => Serve(settings)) { IsBackground = true, Name = "fake menu" };
        _thread.Start();
    }

    /// <summary>Every line the game sent, split into fields.</summary>
    public BlockingCollection<List<string>> Heard { get; } = new BlockingCollection<List<string>>();

    public ManualResetEventSlim GameSaidHello { get; } = new ManualResetEventSlim();

    public void Send(params string[] fields)
    {
        lock (_gate) _writer?.WriteLine(Wire.Line(fields));
    }

    private void Serve((string Name, string Value)[] settings)
    {
        try
        {
            _pipe.WaitForConnection();
            var framer = new LineFramer();
            var buffer = new byte[4096];
            lock (_gate) _writer = new StreamWriter(_pipe, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
            int read;
            while ((read = _pipe.Read(buffer, 0, buffer.Length)) > 0)
            {
                framer.Append(buffer, read);
                while (framer.TryTake(out var line))
                {
                    var fields = Wire.Split(line);
                    if (fields.At(0) == Wire.Hello)
                    {
                        Send(Wire.Hello, Wire.Protocol.ToString());
                        foreach (var (name, value) in settings) Send(Wire.Set, name, value);
                        Send(Wire.Ready);
                        Send(Wire.Menu, Wire.Closed);
                        GameSaidHello.Set();
                    }
                    else if (fields.At(0) != Wire.Beat)
                    {
                        Heard.Add(fields);
                    }
                }
            }
        }
        catch (Exception error) when (error is IOException or ObjectDisposedException or InvalidOperationException)
        {
            // Hung up.
        }
    }

    public void Dispose()
    {
        try
        {
            _pipe.Dispose();
        }
        catch (IOException)
        {
        }

        _thread.Join(2000);
    }
}
