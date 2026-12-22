using Laniakea.Host;

namespace Laniakea;

// The link to a game mod (Laniakea.Bridge).
public sealed partial class LaniakeaApp<TSettings>
{
    private LaniakeaBridge? _bridge;
    private bool _closing;
    private readonly object _bridgeGate = new(); // two threads calling OpenBridge at once must not both open one

    /// <summary>The bridge from <see cref="OpenBridge"/>, or null.</summary>
    public LaniakeaBridge? Bridge => _bridge;

    /// <summary>
    /// Opens a link a mod inside the game connects to with
    /// <c>LaniakeaLink.Connect(name)</c> (the <c>Laniakea.Bridge</c> package). Call it
    /// once, before or after <see cref="Start"/>. Without a
    /// <see cref="LaniakeaOptions.Target"/> the overlay follows the connected game's window.
    /// <code>var bridge = menu.OpenBridge("Bloodshed");
    /// bridge.GameConnected += () => LaniakeaMenu.Notify("Game connected");</code>
    /// See <see cref="LaniakeaBridge"/> for what goes over it. The pipe prefix is
    /// <see cref="RuntimeIdentity.PipePrefix"/>; the compatible default is
    /// <c>Laniakea.Bridge</c>, which already-compiled plugins use.
    /// </summary>
    public LaniakeaBridge OpenBridge(string name) => OpenBridge(name, _options.EffectiveIdentity.PipePrefix);

    /// <summary>
    /// The same as <see cref="OpenBridge(string)"/>, on a pipe with
    /// <paramref name="pipePrefix"/>. The game side has to pass the same value
    /// to <c>LaniakeaLink.Connect(name, pipePrefix)</c>. Null or empty: the
    /// compatible <c>Laniakea.Bridge</c> default.
    /// </summary>
    public LaniakeaBridge OpenBridge(string name, string? pipePrefix)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        lock (_bridgeGate) return OpenBridgeOnce(name, pipePrefix);
    }

    private LaniakeaBridge OpenBridgeOnce(string name, string? pipePrefix)
    {
        ObjectDisposedException.ThrowIf(_closing, this);
        if (_bridge is not null) throw new InvalidOperationException($"This menu already has a bridge (\"{_bridge.Name}\").");
        var game = new GameSettings(Setup, () => _file.MarkChanged(Environment.TickCount64));
        if (game.NotSharedCount > 0)
            Log.Warn($"Bridge \"{name}\": {game.NotSharedCount} settings have ambiguous or invalid wire names and are not shared.");
        var bridge = new LaniakeaBridge(name, new BridgeHooks(
            _life.Post,
            game.SlotsFrom,
            () => Visible,
            processId => _runtime?.FollowProcess(processId),
            () =>
            {
                if (!IsRunning) return false;
                Stop();
                return true;
            },
            Log,
            game.Put), pipePrefix) { SharedSettings = game.Describe() };
        _bridge = bridge;
        Setup.Context.Bridge = bridge;
        Changed += change =>
        {
            if (!bridge.Connected || change.Row is not { } row || row.Control is Lists.IListItemSource
                || game.NameFor(change) is null) return;
            PublishRow(game, bridge, row);
        };
        Setup.Changes.Settled += changes => PublishChangedLists(game, bridge, changes);
        ButtonPressed += press =>
        {
            if (press.ForwardToBridge && bridge.Pressed(press.Name))
                press.Handled = true; // Once routed remotely, don't also run the local [Button] method.
        };
        Shown += () => bridge.MenuToggled(true);
        Hidden += () => bridge.MenuToggled(false);
        Closing += bridge.Dispose; // the game's MenuLost fires: its features turn off
        return bridge;
    }

    private static void PublishChangedLists(GameSettings game, LaniakeaBridge bridge, IReadOnlyList<SettingChange> changes)
    {
        if (!bridge.Connected) return;
        HashSet<Model.Row>? sent = null;
        foreach (var change in changes)
        {
            // A rebind has no value row. An item's value belongs to its
            // outer shared list, not to an independently addressable key.
            if (SharedListRoot(change.Row) is not { } root || !(sent ??= []).Add(root)) continue;
            PublishRow(game, bridge, root);
        }
    }

    // A Changed event carries the live object, including local-only fields.
    // Use the handshake serializer for every update, including hidden [Saved] rows.
    private static void PublishRow(GameSettings game, LaniakeaBridge bridge, Model.Row row)
    {
        if (game.TryWireValue(row, out var name, out var value)) bridge.SettingChanged(name, value);
        else if (name.Length != 0) bridge.SettingSkipped(name);
    }

    private static Model.Row? SharedListRoot(Model.Row? row)
    {
        while (row is { Member: { Persisted: true, Shared: true } })
        {
            if (row.OwningList is not { } owner)
                return row.Control is Lists.IListItemSource ? row : null;
            row = owner;
        }
        return null;
    }
}
