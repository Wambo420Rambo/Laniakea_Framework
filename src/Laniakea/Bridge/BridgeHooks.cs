namespace Laniakea;

/// <summary>What a bridge needs from its app.</summary>
internal sealed record BridgeHooks(
    Action<Action> Post,
    Func<IEnumerable<(string Name, object? Value)>> Settings,
    Func<bool> Visible,
    Action<int> Follow,
    Func<bool> Stop,
    LaniakeaLog Log,
    Func<string, string, string?> Put);
