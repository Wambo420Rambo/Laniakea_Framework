using Laniakea.Genres.Anime;
using Laniakea.Genres.Racing;
using Laniakea.Genres.Shooter;
using Laniakea.Genres.Survival;

// Four example menus, one per kind of game. Each lives in its own folder:
//   <Genre>Settings.cs  the attribute pages (what the user sees and what is saved)
//   <Genre>Menu.cs      the code around it: theme, code pages, panels, overlay drawing
// Every menu has its own title and DataDirectory (data/<genre> next to the exe),
// so each keeps its own settings and configs.
//
//   dotnet run -- shooter     tactical shooter   "Arctic Ops"
//   dotnet run -- survival    open-world survival "Overgrowth"
//   dotnet run -- anime       anime action RPG   "Sakura Dusk"
//   dotnet run -- racing      street racing      "Neon Drift"
//
// Insert shows and hides a menu, End closes it.

var choice = args.Length > 0 ? args[0] : Ask();
return choice.Trim().ToLowerInvariant() switch
{
    "1" or "shooter" => ShooterMenu.Run(),
    "2" or "survival" => SurvivalMenu.Run(),
    "3" or "anime" => AnimeMenu.Run(),
    "4" or "racing" => RacingMenu.Run(),
    _ => Unknown(choice),
};

static string Ask()
{
    Console.WriteLine("Which example menu?");
    Console.WriteLine("  1  shooter   (Arctic Ops)");
    Console.WriteLine("  2  survival  (Overgrowth)");
    Console.WriteLine("  3  anime     (Sakura Dusk)");
    Console.WriteLine("  4  racing    (Neon Drift)");
    Console.Write("> ");
    return Console.ReadLine() ?? "";
}

static int Unknown(string choice)
{
    Console.WriteLine($"No example called \"{choice}\". Use shooter, survival, anime or racing.");
    return 1;
}
