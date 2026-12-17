using System.Diagnostics;
using Laniakea.Bridge;

// This executable references only the packaged game library, not the menu.
if (args.Length != 2 || !bool.TryParse(args[1], out var initial)) return 2;

try
{
    using var link = LaniakeaLink.Connect(args[0]);
    WaitFor(() => link.Connected, "Bridge did not reach ready.");
    if (link.Get("Enabled", !initial) != initial)
        throw new InvalidOperationException("The startup setting did not reach the game process.");

    link.Set("Enabled", !initial);
    WaitFor(() => link.Get("Enabled", initial) != initial, "The changed setting did not echo back to the game process.");
    return 0;

    void WaitFor(Func<bool> done, string failure)
    {
        var clock = Stopwatch.StartNew();
        do
        {
            link.Poll();
            if (link.Problem is { } problem) throw new InvalidOperationException($"{failure} {problem}");
            if (done()) return;
            Thread.Sleep(10);
        } while (clock.Elapsed < TimeSpan.FromSeconds(8));

        throw new TimeoutException(failure);
    }
}
catch (Exception error)
{
    Console.Error.WriteLine(error);
    return 1;
}
