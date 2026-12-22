using System.Numerics;
using Laniakea;

namespace MockMemory;

/// <summary>
/// One method per feature, the way a first cheat project is usually laid out:
/// Esp(), Aimbot(), Immortality(), NoRecoil(), InfiniteAmmo(), SpeedHack().
/// Each one is a mock: it reads and writes <see cref="MockProcess"/>'s fake memory and
/// nothing else. The point is the wiring: menu setting -> feature method -> "memory" -> drawing.
/// </summary>
public sealed class GameHook
{
    /// <summary>The one hook, for the settings' [Label] rows.</summary>
    public static GameHook? Instance { get; private set; }

    private readonly Settings _settings;
    private readonly LaniakeaLog _log;

    public MockProcess Memory { get; } = new();
    public string Status => Memory.Attached ? $"Attached to {Memory.Name} (simulated)" : "Detached";

    // The last values the features read, shown in the menu.
    public float LastHealth { get; private set; }
    public int LastAmmo { get; private set; }
    public int LastPlayerCount { get; private set; }

    public GameHook(Settings settings, LaniakeaLog log)
    {
        _settings = settings;
        _log = log;
        Instance = this;
    }

    public void Attach(string processName)
    {
        if (Memory.Attach(processName)) _log.Info($"[mock] attached to {processName}: no real process is opened");
    }

    public void Detach()
    {
        Memory.Detach();
        _log.Info("[mock] detached");
    }

    /// <summary>Runs every hook tick on the hook's own thread (Program.cs): the features that change the game.</summary>
    public void Tick()
    {
        if (!Memory.Attached) return;
        LastHealth = Memory.Read(Layout.LocalHealth, 0f);
        LastAmmo = Memory.Read(Layout.LocalAmmo, 0);

        if (_settings.Immortality) Immortality();
        if (_settings.InfiniteAmmo) InfiniteAmmo();
        NoRecoil(); // also writes the stock recoil back when it is off
        SpeedHack(); // also writes the normal speed back when it is off
        if (_settings.Aimbot && _settings.AimKey.IsActive) Aimbot();
    }

    // ── The features ────────────────────────────────────────────────────

    /// <summary>Mock ESP: reads every player's fake position and draws a box on the overlay.</summary>
    public void Esp(DrawContext draw)
    {
        if (!Memory.Attached) return;
        var screen = draw.Target;
        var count = Memory.Read(Layout.PlayerCount, 0);
        LastPlayerCount = count;
        var crosshair = Crosshair(screen);

        for (var i = 0; i < count; i++)
        {
            var team = Memory.Read(Layout.Player(i, Layout.Team), 0);
            var friendly = team == 1;
            if (friendly && !_settings.EspTeam) continue;
            var visible = Memory.Read(Layout.Player(i, Layout.Visible), true);
            if (!visible && _settings.EspVisibleOnly) continue;

            var at = screen.Min + new Vector2(Memory.Read(Layout.Player(i, Layout.X), 0f), Memory.Read(Layout.Player(i, Layout.Y), 0f)) * screen.Size;
            var height = (float)_settings.BoxHeight;
            var box = new Laniakea.Rendering.Rect(at.X - height / 4, at.Y - height / 2, height / 2, height);
            var colour = friendly ? _settings.TeamColor : visible ? _settings.EnemyColor : _settings.HiddenColor;

            if (_settings.EspBoxes) draw.Frame(box, colour, 2f, 1.5f);
            if (_settings.EspLines) draw.Line(new Vector2(screen.Center.X, screen.Max.Y), new Vector2(at.X, box.Max.Y), colour);
            if (_settings.EspNames) draw.Text(new Vector2(at.X, box.Y - 16), Memory.Read(Layout.Player(i, Layout.Name), "?"), colour, align: Laniakea.Rendering.Align.Center);
            if (_settings.EspHealth)
            {
                var health = Math.Clamp(Memory.Read(Layout.Player(i, Layout.Health), 0f) / 100f, 0f, 1f);
                draw.Box(new Laniakea.Rendering.Rect(box.X - 6, box.Y, 3, box.H), draw.Theme.Surface3);
                draw.Box(new Laniakea.Rendering.Rect(box.X - 6, box.Y + box.H * (1 - health), 3, box.H * health), draw.Theme.Mint);
            }
        }

        // Where the game's view points (the fake crosshair), and the aimbot's reach.
        draw.Circle(crosshair, 4f, draw.Theme.Ink, 1.5f);
        if (_settings.Aimbot && _settings.DrawReach)
            draw.Circle(crosshair, _settings.AimReach * screen.W, draw.Theme.AccentLine, 1f);
    }

    /// <summary>Mock aimbot: finds the closest enemy to the fake crosshair and writes the view toward it.</summary>
    public void Aimbot()
    {
        var view = new Vector2(Memory.Read(Layout.ViewX, 0.5f), Memory.Read(Layout.ViewY, 0.5f));
        Vector2? best = null;
        var bestDistance = _settings.AimReach;
        var count = Memory.Read(Layout.PlayerCount, 0);
        for (var i = 0; i < count; i++)
        {
            if (Memory.Read(Layout.Player(i, Layout.Team), 0) == 1) continue; // teammate
            var target = new Vector2(Memory.Read(Layout.Player(i, Layout.X), 0f), Memory.Read(Layout.Player(i, Layout.Y), 0f));
            var distance = Vector2.Distance(view, target);
            if (distance < bestDistance) (best, bestDistance) = (target, distance);
        }
        if (best is not { } aim) return;
        var next = Vector2.Lerp(view, aim, _settings.AimSmooth);
        Memory.Write(Layout.ViewX, next.X);
        Memory.Write(Layout.ViewY, next.Y);
    }

    /// <summary>Mock immortality: writes full health back every tick.</summary>
    public void Immortality() => Memory.Write(Layout.LocalHealth, 100f);

    /// <summary>Mock infinite ammo: keeps the magazine full.</summary>
    public void InfiniteAmmo() => Memory.Write(Layout.LocalAmmo, 30);

    /// <summary>Mock no recoil: sets the weapon's kick per shot to zero, so a shot doesn't move the view.</summary>
    public void NoRecoil() => Memory.Write(Layout.Recoil, _settings.NoRecoil ? 0f : MockGame.StockRecoil);

    /// <summary>Mock speed hack: the fake game multiplies everyone's walking by this.</summary>
    public void SpeedHack() => Memory.Write(Layout.LocalSpeed, _settings.SpeedHack ? _settings.Speed : 1f);

    private Vector2 Crosshair(Laniakea.Rendering.Rect screen) =>
        screen.Min + new Vector2(Memory.Read(Layout.ViewX, 0.5f), Memory.Read(Layout.ViewY, 0.5f)) * screen.Size;
}
