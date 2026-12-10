using Laniakea.Customization;
using Laniakea.Customization.Astra;
using Laniakea.Customization.Wayfinder;

//   dotnet run -- custom     Astra      its own sidebar, two custom controls, a theme that changes live
//   dotnet run -- complex    Wayfinder  generated settings, hand-drawn pages, HUD panels, a table and a chart
//
// Insert shows and hides a menu, End closes it.

switch (SampleMode.Parse(args))
{
    case Mode.Custom:
        AstraMenu.Run();
        return 0;
    case Mode.Complex:
        WayfinderMenu.Run();
        return 0;
    default:
        Console.Error.WriteLine(SampleMode.Usage);
        return 1;
}
