using System.Numerics;

namespace Laniakea.Host;

/// <summary>The mouse buttons this frame and last, per app (for <see cref="Mouse"/>).</summary>
internal sealed class MouseState
{
    private readonly bool[] _now = new bool[5];
    private readonly bool[] _before = new bool[5];
    private Vector2 _last = new(float.NaN);

    public Vector2 Delta { get; private set; }

    public void Set(int button, bool down)
    {
        _before[button] = _now[button];
        _now[button] = down;
    }

    public void Move(Vector2 position)
    {
        Delta = float.IsNaN(_last.X) || !float.IsFinite(position.X) ? Vector2.Zero : position - _last;
        _last = position;
    }

    public bool Down(int button) => (uint)button < 5 && _now[button];

    public bool Pressed(int button) => (uint)button < 5 && _now[button] && !_before[button];

    public bool Released(int button) => (uint)button < 5 && !_now[button] && _before[button];
}
