using System.Diagnostics;
using Laniakea.Bridge;

// This executable references only the packaged game library, not the menu.
var collections = args.Length == 3 && args[2] == "--collections";
if ((!collections && args.Length != 2) || !bool.TryParse(args[1], out var initial)) return 2;

try
{
    using var link = LaniakeaLink.Connect(args[0]);
    WaitFor(() => link.Connected, "Bridge did not reach ready.");
    if (link.Get("Enabled", !initial) != initial)
        throw new InvalidOperationException("The startup setting did not reach the game process.");

    if (collections) CheckCollections("before");
    link.Set("Enabled", !initial);
    WaitFor(() => link.Get("Enabled", initial) != initial, "The changed setting did not echo back to the game process.");
    if (collections)
    {
        WaitFor(() => link.Get("Recent", "").Contains("after") && link.Get("Profiles", "").Contains("after"),
            "AOT collection updates did not arrive.");
        CheckCollections("after");
    }
    return 0;

    void CheckCollections(string expected)
    {
        var recent = link.Get("Recent", "");
        var profiles = link.Get("Profiles", "");
        if (!recent.Contains(expected) || !profiles.Contains(expected) ||
            profiles.Contains("Local") || profiles.Contains("private-path"))
            throw new InvalidOperationException("The AOT bridge collection projection was incorrect.");
    }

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
