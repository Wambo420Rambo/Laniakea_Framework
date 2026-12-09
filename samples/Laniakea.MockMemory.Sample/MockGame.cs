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
    public const ulong Recoil      = 0x010C;  // float, how far the view kicks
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

    public MockGame(MockProcess memory)
    {
        _memory = memory;
        _memory.GameWrite(Layout.LocalHealth, 100f);
        _memory.GameWrite(Layout.LocalAmmo, 30);
        _memory.GameWrite(Layout.LocalSpeed, 1f);
        _memory.GameWrite(Layout.Recoil, 0f);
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

    private void Loop()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var nextShot = 0.0;
        while (!_stop.IsCancellationRequested)
        {
            var t = clock.Elapsed.TotalSeconds;
            var speed = _memory.GameRead(Layout.LocalSpeed, 1f);

            // Players walk on looping paths; health drifts so the bars move.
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

            // The local player gets hurt and shoots now and then.
            var health = _memory.GameRead(Layout.LocalHealth, 100f);
            _memory.GameWrite(Layout.LocalHealth, health <= 1f ? 100f : health - 0.08f); // "respawn" at 0
            if (t >= nextShot)
            {
                nextShot = t + 0.35;
                var ammo = _memory.GameRead(Layout.LocalAmmo, 30);
                _memory.GameWrite(Layout.LocalAmmo, ammo <= 0 ? 30 : ammo - 1);
                _memory.GameWrite(Layout.Recoil, 0.04f); // every shot kicks the view
            }

            // Recoil fades, and the view drifts back to the middle unless something holds it.
            _memory.GameWrite(Layout.Recoil, _memory.GameRead(Layout.Recoil, 0f) * 0.9f);
            var viewX = _memory.GameRead(Layout.ViewX, 0.5f);
            var viewY = _memory.GameRead(Layout.ViewY, 0.5f) - _memory.GameRead(Layout.Recoil, 0f) * 0.05f;
            _memory.GameWrite(Layout.ViewX, viewX + (0.5f - viewX) * 0.02f);
            _memory.GameWrite(Layout.ViewY, viewY + (0.5f - viewY) * 0.02f);

            Thread.Sleep(16);
        }
    }

    public void Dispose() => _stop.Cancel();
}
