namespace Laniakea;

/// <summary>What a bridge needs from its app.</summary>
internal sealed record BridgeHooks(
    Action<Action> Post,
    Func<int, IEnumerable<BridgeSetting>> SettingsFrom,
    Func<bool> Visible,
    Action<int> Follow,
    Func<bool> Stop,
    LaniakeaLog Log,
    Func<string, string, string?> Put);

// The index still advances across a missing nested owner; a null leaf value is available.
internal readonly record struct BridgeSetting(string Name, object? Value, bool Available = true, bool Failed = false);
