using Laniakea;

if (args.Length != 1 || !args[0].EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine("Usage: dotnet run -- <game-executable-name.exe>");
    return 2;
}

using var menu = LaniakeaMenu.Create(new Settings(), new LaniakeaOptions
{
    Title = "BepInEx Bridge Starter",
    Target = args[0],
    MenuKey = Key.Insert,
    AutoSave = true,
    SettingsFile = "bridge-starter.settings.json",
    LogPage = true,
    LogFile = "bridge-starter.log",
    CloseWhenTargetExits = true,
});
try
{
    menu.OpenBridge("Sample");
    menu.Log.Info("Overlay starting. Check BepInEx/LogOutput.log for the game-side connection.");
    menu.Run();
    if (menu.Error is null) return 0;
    Console.Error.WriteLine("The overlay stopped with an error. Check bridge-starter.log and error.log.");
}
catch (Exception error)
{
    menu.Log.Error("Could not start the Bridge starter", error);
    Console.Error.WriteLine("The Bridge starter could not open. Check bridge-starter.log.");
}
return 1;

public sealed class Settings
{
    [Page("Connection")]
    [Section("Smoke test")]
    [Toggle(Label = "Log test")]
    public bool LogTest = false;
}
