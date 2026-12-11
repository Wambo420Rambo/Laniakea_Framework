namespace MockMemory;

/// <summary>
/// The made-up memory layout of the pretend game "Nightfall Arena". A real tool would
/// get such numbers from its own research on its own game; these exist only here.
/// Positions are 0–1 across the screen to keep the drawing simple.
/// </summary>
public static class Layout
{
    public const ulong LocalHealth = 0x0100;  // float
    public const ulong LocalAmmo   = 0x0104;  // int
    public const ulong LocalSpeed  = 0x0108;  // float, 1 = normal
    public const ulong Recoil      = 0x010C;  // float, the weapon's kick per shot (0.04 stock)
    public const ulong ViewX       = 0x0110;  // float, where the crosshair points
    public const ulong ViewY       = 0x0114;  // float
    public const ulong PlayerCount = 0x0200;  // int
    public const ulong Players     = 0x1000;  // first player
    public const ulong Stride      = 0x0020;  // bytes per player

    // Fields of one player, added to Players + index * Stride.
    public const ulong X = 0x00, Y = 0x04, Health = 0x08, Team = 0x0C, Name = 0x10, Visible = 0x14;

    public static ulong Player(int index, ulong field) => Players + (ulong)index * Stride + field;
}

/// <summary>
/// Runs the pretend game on its own thread: players walk around, the local player takes
/// damage and fires. It only reads and writes <see cref="MockProcess"/>'s dictionary,
/// so the features in <see cref="GameHook"/> see a "live" game to work against.
/// </summary>
public sealed class MockGame : IDisposable
{
    private static readonly string[] Names = ["Wraith", "Ember", "Quill", "Basalt", "Moth", "Tundra", "Sable", "Fen"];
    private readonly MockProcess _memory;
    private readonly CancellationTokenSource _stop = new();

    /// <summary>The weapon's kick per shot before anything changes it.</summary>
    public const float StockRecoil = 0.04f;

    public MockGame(MockProcess memory)
    {
        _memory = memory;
        _memory.GameWrite(Layout.LocalHealth, 100f);
        _memory.GameWrite(Layout.LocalAmmo, 30);
        _memory.GameWrite(Layout.LocalSpeed, 1f);
        _memory.GameWrite(Layout.Recoil, StockRecoil);
        _memory.GameWrite(Layout.ViewX, 0.5f);
        _memory.GameWrite(Layout.ViewY, 0.5f);
        _memory.GameWrite(Layout.PlayerCount, Names.Length);
        for (var i = 0; i < Names.Length; i++)
        {
            _memory.GameWrite(Layout.Player(i, Layout.Name), Names[i]);
            _memory.GameWrite(Layout.Player(i, Layout.Team), i % 3 == 0 ? 1 : 2); // team 1 = yours
            _memory.GameWrite(Layout.Player(i, Layout.Health), 100f);
        }
        new Thread(Loop) { IsBackground = true, Name = "Mock game" }.Start();
    }

    // How often the pretend game updates its memory: about 1000 times a second, like a game
    // running far above the screen's refresh rate. At 60 or fewer updates a second
    // (Thread.Sleep(16) really waits ~31 ms on Windows) every ESP box and the crosshair stood
    // still for several frames of a 144-240 Hz screen and then jumped: they ghosted.
    private const int TickMilliseconds = 1;

    private void Loop()
    {
        using var timer = TimerResolution.Fine(); // so Sleep(1) waits ~1 ms, not ~15.6 ms
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var last = 0.0;
        var nextShot = 0.0;
        var kick = 0f;             // the view kick still being applied, the game's own state
        var heldUntil = 0.0;       // the hook moved the view: don't pull it back until then
        float? wroteX = null, wroteY = null;
        while (!_stop.IsCancellationRequested)
        {
            var t = clock.Elapsed.TotalSeconds;
            var dt = (float)Math.Min(t - last, 0.1); // seconds since the last tick
            last = t;
            var speed = _memory.GameRead(Layout.LocalSpeed, 1f);

            // Players walk on looping paths; health drifts so the bars move.
            // Positions are a function of the clock, so they are right however often this runs.
            for (var i = 0; i < Names.Length; i++)
            {
                var phase = i * 0.8;
                var x = 0.5 + 0.38 * Math.Sin(t * 0.21 * speed + phase) * Math.Cos(t * 0.13 + i);
                var y = 0.5 + 0.30 * Math.Sin(t * 0.17 * speed + phase * 1.7);
                _memory.GameWrite(Layout.Player(i, Layout.X), (float)x);
                _memory.GameWrite(Layout.Player(i, Layout.Y), (float)y);
                _memory.GameWrite(Layout.Player(i, Layout.Health), (float)(55 + 45 * Math.Sin(t * 0.3 + i)));
                _memory.GameWrite(Layout.Player(i, Layout.Visible), Math.Sin(t * 0.5 + i * 2) > -0.3);
            }

            // The local player gets hurt (5 HP a second) and shoots now and then.
            var health = _memory.GameRead(Layout.LocalHealth, 100f);
            _memory.GameWrite(Layout.LocalHealth, health <= 1f ? 100f : health - 5f * dt); // "respawn" at 0
            if (t >= nextShot)
            {
                nextShot = t + 0.35;
                var ammo = _memory.GameRead(Layout.LocalAmmo, 30);
                _memory.GameWrite(Layout.LocalAmmo, ammo <= 0 ? 30 : ammo - 1);
                kick = _memory.GameRead(Layout.Recoil, StockRecoil); // every shot kicks the view by the weapon's recoil
            }

            // The kick fades, and the view drifts back to the middle unless something holds it.
            // Same speeds as the old 60-ticks-a-second loop, scaled by the real time that passed.
            var ticks = dt * 60f;
            kick *= MathF.Pow(0.9f, ticks);
            var viewX = _memory.GameRead(Layout.ViewX, 0.5f);
            var viewY = _memory.GameRead(Layout.ViewY, 0.5f);
            // Someone else wrote the view since our last tick (the aimbot): it holds the view for a
            // moment. Pulling it back between two hook ticks made the crosshair shake.
            if (viewX != wroteX || viewY != wroteY) heldUntil = t + 0.1;
            var pull = t < heldUntil ? 0f : 1f - MathF.Pow(0.98f, ticks);
            viewY -= kick * 0.05f * ticks;
            viewX += (0.5f - viewX) * pull;
            viewY += (0.5f - viewY) * pull;
            _memory.GameWrite(Layout.ViewX, viewX);
            _memory.GameWrite(Layout.ViewY, viewY);
            (wroteX, wroteY) = (viewX, viewY);

            Thread.Sleep(TickMilliseconds);
        }
    }

    public void Dispose() => _stop.Cancel();
}
