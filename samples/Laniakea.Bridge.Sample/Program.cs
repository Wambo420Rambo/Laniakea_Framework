using Laniakea.Bridge;

// A pretend game loop. Everything below is what a mod would do in its plugin class.
using var link = LaniakeaLink.Connect("Sample"); // the name the menu passed to OpenBridge

link.MenuConnected += () => Console.WriteLine("Menu connected.");
link.MenuLost += () => Console.WriteLine("Menu lost: every feature off, game state restored.");
link.MenuToggled += open => Console.WriteLine(open ? "Menu opened." : "Menu closed.");
link.Changed += (name, value) => Console.WriteLine($"{name} = {value}");

// A [Button] in the menu: this runs inside Poll, on the game's thread.
link.On("TestNotification", () => link.Note("The game got the button", LinkNotice.Success));

Console.WriteLine("Waiting for the menu (start Laniakea.Sample). Ctrl+C quits.");
var frame = 0;
while (true)
{
    link.Poll(); // once per game frame: callbacks run here

    // Reading settings: the fallback is used while no menu is connected, so features default to off.
    var aimbot = link.Get("Enabled", false);
    var fov = link.Get("Fov", 0f);
    if (++frame % 120 == 0)
    {
        Console.WriteLine($"frame {frame}: aim {(aimbot ? "on" : "off")}, fov {fov}");
        link.Publish("Frame", frame); // the menu reads it with menu.Bridge.Value("Frame", 0)
    }

    Thread.Sleep(16); // ~60 frames a second
}
