using System;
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
/// if (link.Get("Immortality", false)) player.Health = player.MaxHealth;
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

    // Cap on distinct setting, warning and missing-setting names tracked per connection.
    internal const int MaxTracked = 10_000;

    // The menu drops a client that says nothing for 15 seconds: a beat at most every 5 keeps a slow
    // send thread well inside that. The floor keeps a typo (0) from turning the beat into a busy loop.
    internal static readonly TimeSpan MinHeartbeat = TimeSpan.FromMilliseconds(50);
    internal static readonly TimeSpan MaxHeartbeat = TimeSpan.FromSeconds(5);

    private static TimeSpan _defaultHeartbeat = TimeSpan.FromMilliseconds(1000);
    private TimeSpan _heartbeat = _defaultHeartbeat;

    /// <summary>
    /// The <see cref="Heartbeat"/> a new link starts with: a second by default.
    /// Changing it doesn't change links that already exist (each plugin's link keeps its own),
    /// and it is kept between 50 ms and 5 s, inside the menu's 15-second timeout.
    /// </summary>
    public static TimeSpan HeartbeatInterval
    {
        get => _defaultHeartbeat;
        set => _defaultHeartbeat = ClampHeartbeat(value);
    }

    /// <summary>
    /// How often this connected link says it is still alive (the menu drops a
    /// silent client). Sent from the bridge's own send thread, so a game whose
    /// update loop pauses (loading screen, minimized) stays connected; only a
    /// game process that exits (or a broken pipe) ends the connection; a hung main
    /// thread alone does not. Starts as <see cref="HeartbeatInterval"/>; kept between
    /// 50 ms and 5 s, so it can never outlast the menu's 15-second timeout.
    /// </summary>
    public TimeSpan Heartbeat
    {
        get => _heartbeat;
        set => _heartbeat = ClampHeartbeat(value);
    }

    private static TimeSpan ClampHeartbeat(TimeSpan value) =>
        value < MinHeartbeat ? MinHeartbeat : value > MaxHeartbeat ? MaxHeartbeat : value;

    private readonly string _pipe;
    private readonly string _name;
    private readonly object _gate = new object();
    private readonly Dictionary<string, SettingEntry> _values = new Dictionary<string, SettingEntry>(StringComparer.Ordinal);
    private readonly Dictionary<string, List<ButtonSubscription>> _buttons = new Dictionary<string, List<ButtonSubscription>>(StringComparer.Ordinal);
    private const int OutgoingLimit = 1024;
    // The writer and its producers can only reach the queue of the session they captured.
    private sealed class Session
    {
        public readonly BufferedLines Outgoing = new(OutgoingLimit);

        /// <summary>The protocol the menu answered with: from 4 on it sends "beat" while quiet.</summary>
        public int MenuVersion;
    }

    /// <summary>How long a menu of protocol 4 or newer may send nothing before it is taken for hung (the test seam).</summary>
    internal TimeSpan MenuTimeout = TimeSpan.FromSeconds(15);
    private int _droppedCallbacks;
    private readonly CancellationTokenSource _stop = new CancellationTokenSource();
    private readonly Thread _thread;
    private volatile Session? _readySession;
    private volatile bool _menuOpen;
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
    public bool Connected => _readySession is not null;

    /// <summary>True while the menu is showing.</summary>
    public bool MenuOpen => Connected && _menuOpen;

    /// <summary>
    /// Connection failure or incomplete settings sync, otherwise null.
    /// Check this even while connected. <see cref="Log"/> may include technical details.
    /// </summary>
    public string? Problem => _problem ?? (SyncIncomplete
        ? "Settings sync incomplete. Check types and size limits, then reconnect." : null);

    /// <summary>Raised in <see cref="Poll"/> when the menu reaches ready. Check <see cref="Problem"/> for skipped settings.</summary>
    public event Action? MenuConnected;

    /// <summary>
    /// Raised in <see cref="Poll"/> when the menu goes away (closed, panic key, crashed).
    /// Restore the game here. The callback reports the loss in order, even if a new menu
    /// connects before you poll; check Connected for the current state. Get returns its fallback while disconnected or when the setting is missing or cannot convert.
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
