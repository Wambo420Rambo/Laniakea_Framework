using Laniakea.Bridge;

// A pretend game loop. Everything below is what a mod would do in its plugin class.
using var link = LaniakeaLink.Connect("Sample"); // the name the menu passed to OpenBridge

link.MenuConnected += () => Console.WriteLine("Menu connected.");
link.MenuLost += () => Console.WriteLine("Menu lost: every feature off, game state restored.");
link.MenuToggled += open => Console.WriteLine(open ? "Menu opened." : "Menu closed.");
link.Changed += (name, value) => Console.WriteLine($"{name} = {value}");

// Settings read every frame: a handle finds the setting once and parses it once per change.
// The fallback is used while no menu is connected, so features default to off.
var enabled = link.Setting("Enabled", false);
var fov = link.Setting("Fov", 0f);

// A [Button] in the menu: this runs inside Poll, on the game's thread.
link.On("TestNotification", () => link.Note("The game got the button", LinkNotice.Success));

Console.WriteLine("Waiting for the menu (start Laniakea.Sample). Ctrl+C quits.");
var frame = 0;
while (true)
{
    link.Poll(); // once per game frame: callbacks run here

    if (++frame % 120 == 0)
    {
        Console.WriteLine($"frame {frame}: aim {(enabled.Value ? "on" : "off")}, fov {fov.Value}");
        link.Publish("Frame", frame); // the menu reads it with menu.Bridge.Value("Frame", 0)
    }

    Thread.Sleep(16); // ~60 frames a second
}
