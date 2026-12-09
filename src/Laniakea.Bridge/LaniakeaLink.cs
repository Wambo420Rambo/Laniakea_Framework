using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;

namespace Laniakea.Bridge;

/// <summary>
/// The game side of a Laniakea UI menu. Connect once when your mod loads, call
/// <see cref="Poll"/> from the game's update loop, and read the menu's settings.
/// <code>var link = LaniakeaLink.Connect("Bloodshed");
/// link.On("AddRevives", () => player.Revives += 3); // a [Button] in the menu
/// // every frame, on the game's thread:
/// link.Poll();
/// if (link.Get("Immortal", false)) player.Health = player.MaxHealth;
/// link.Publish("Enemies", enemies.Count);            // shown in the menu
/// link.Note("Saved");                                 // a notification in the menu</code>
/// Reconnects on its own: start the game and the menu in any order.
/// <para>Threads: the pipe is read on a background thread. <see cref="Get{T}"/>,
/// <see cref="Publish"/> and <see cref="Note"/> work from any thread. Callbacks
/// (<see cref="On"/>, <see cref="Changed"/>, <see cref="MenuConnected"/>,
/// <see cref="MenuLost"/>, <see cref="MenuToggled"/>) only run inside <see cref="Poll"/>,
/// on the thread that calls it, so they can touch game objects safely.</para>
/// <para>Safe by default: while the menu isn't connected (not started, closed,
/// crashed) every <see cref="Get{T}"/> returns its fallback, so features that
/// default to off are off. Use <see cref="MenuLost"/> to undo anything else.</para>
/// </summary>
public sealed partial class LaniakeaLink : IDisposable
{
    private const int RetryMilliseconds = 1000;

    // How many callbacks may wait for Poll before the oldest are dropped.
    internal const int MaxQueuedCallbacks = 10_000;

    /// <summary>
    /// How often a connected game says it is still alive (the menu drops a
    /// silent client). Sent from the bridge's own send thread, so a game whose
    /// update loop pauses (loading screen, minimized) stays connected; only a
    /// game process that exits (or a broken pipe) ends the connection; a hung main
    /// thread alone does not. A second by default; set it from a test if needed.
    /// </summary>
    public static TimeSpan HeartbeatInterval { get; set; } = TimeSpan.FromMilliseconds(1000);

    private readonly string _pipe;
    private readonly string _name;
    private int _lastBeat;
    private readonly object _gate = new object();
    private readonly Dictionary<string, string> _values = new Dictionary<string, string>(StringComparer.Ordinal);
    private readonly Dictionary<string, List<Action>> _buttons = new Dictionary<string, List<Action>>(StringComparer.Ordinal);
    private readonly ConcurrentQueue<Action> _callbacks = new ConcurrentQueue<Action>();
    private const int OutgoingLimit = 1024;
    private readonly BlockingCollection<string> _outgoing = new BlockingCollection<string>(OutgoingLimit);
    private int _droppedCallbacks;
    private readonly CancellationTokenSource _stop = new CancellationTokenSource();
    private readonly Thread _thread;
    private volatile bool _connected;
    private volatile bool _menuOpen;
    private volatile int _menuProtocol = Wire.Protocol;
    private volatile string? _problem;
    private volatile NamedPipeClientStream? _current;

    private LaniakeaLink(string name, string? pipePrefix)
    {
        _name = name.Trim();
        _pipe = Wire.PipeName(_name, pipePrefix);
        _thread = new Thread(Run) { IsBackground = true, Name = "bridge" };
        _thread.Start();
    }

    /// <summary>Starts connecting to the menu whose bridge is called <paramref name="name"/> (its <c>OpenBridge</c> name). Returns at once.</summary>
    public static LaniakeaLink Connect(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("The bridge needs a name, the same as the menu's OpenBridge.", nameof(name));
        return new LaniakeaLink(name, null);
    }

    /// <summary>
    /// Starts connecting on a pipe with <paramref name="pipePrefix"/>: pass the
    /// same value the menu set as <c>LaniakeaOptions.Identity.PipePrefix</c>. Null
    /// or empty: the compatible <c>Laniakea.Bridge</c> default.
    /// </summary>
    public static LaniakeaLink Connect(string name, string? pipePrefix)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("The bridge needs a name, the same as the menu's OpenBridge.", nameof(name));
        return new LaniakeaLink(name, pipePrefix);
    }

    /// <summary>True while the menu is connected.</summary>
    public bool Connected => _connected;

    /// <summary>True while the menu is showing.</summary>
    public bool MenuOpen => _menuOpen;

    /// <summary>
    /// Why the connection was refused, or null: the menu refused it, or this
    /// link refused a menu that speaks a different bridge protocol.
    /// </summary>
    public string? Problem => _problem;

    /// <summary>Raised in <see cref="Poll"/> when the menu connects (all settings have arrived by then).</summary>
    public event Action? MenuConnected;

    /// <summary>
    /// Raised in <see cref="Poll"/> when the menu goes away (closed, panic key, crashed).
    /// Turn every feature off and restore the game here. <see cref="Get{T}"/> already returns fallbacks.
    /// </summary>
    public event Action? MenuLost;

    /// <summary>Raised in <see cref="Poll"/> when a setting changes in the menu: its name and new value as text.</summary>
    public event Action<string, string>? Changed;

    /// <summary>Raised in <see cref="Poll"/> when the menu opens (true) or closes (false).</summary>
    public event Action<bool>? MenuToggled;

    /// <summary>
    /// Raised in <see cref="Poll"/> when one of the callbacks above throws. The
    /// other callbacks still run; an error in this handler is swallowed too.
    /// </summary>
    public event Action<Exception>? CallbackFailed;
}
