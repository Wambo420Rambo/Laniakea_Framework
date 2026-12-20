using Laniakea.Rendering;

namespace Laniakea.Host;

/// <summary>
/// Everything one app keeps while it runs: its pictures, fonts, scale,
/// notifications, picture dialog and whether binds are paused. Nothing of
/// this lives in a static, so a closed app leaves nothing behind and two
/// apps don't share state. Like ImGui's own current context, one context is
/// "current": the app's runtime makes its own current at the start of each
/// frame, and the static helpers (<see cref="Fonts"/>, <see cref="Textures"/>,
/// <see cref="Notifications"/> ...) work on it.
/// </summary>
internal sealed partial class LaniakeaContext
{
    // The only mutable static in Laniakea UI: which app's context the helpers use.
    private static volatile LaniakeaContext? _current;

    /// <summary>The current app's context (a fresh one if no app has run yet, as in tests).</summary>
    public static LaniakeaContext Current
    {
        get
        {
            if (_current is { } current) return current;
            var created = new LaniakeaContext();
            return Interlocked.CompareExchange(ref _current, created, null) ?? created;
        }
    }

    /// <summary>Makes this the context the static helpers use.</summary>
    public void MakeCurrent() => _current = this;

    internal void ReleaseCurrent() => Interlocked.CompareExchange(ref _current, null, this);

    // The one running app of this process. The current context above, ImGui's
    // own context and the static helpers are process-wide, so two running
    // menus would switch them under each other: a second one is refused.
    private static volatile RunningApp? _running;

    private sealed record RunningApp(object Owner, string Title);

    /// <summary>
    /// Claims "the running app" for <paramref name="owner"/>. Returns null on
    /// success, else the title of the app that already runs in this process.
    /// </summary>
    public static string? ClaimProcess(object owner, string title)
    {
        var mine = new RunningApp(owner, title);
        var before = Interlocked.CompareExchange(ref _running, mine, null);
        return before is null || ReferenceEquals(before.Owner, owner) ? null : before.Title;
    }

    /// <summary>Gives the claim back (the app closed or failed to start).</summary>
    public static void ReleaseProcess(object owner)
    {
        if (_running is { } running && ReferenceEquals(running.Owner, owner))
            Interlocked.CompareExchange(ref _running, null, running);
    }

    private bool _claimed;

    /// <summary>
    /// The context for a new app. The context made by calls before any app
    /// existed (CustomIcons.Add, Sound.Master) is taken over rather than lost.
    /// A new one is not made current here (building a menu must not switch a
    /// running one's state); starting the app does that.
    /// </summary>
    public static LaniakeaContext Claim()
    {
        var current = Current;
        lock (current)
        {
            if (!current._claimed)
            {
                current._claimed = true;
                return current;
            }
        }

        return new LaniakeaContext { _claimed = true };
    }

    private volatile bool _keyboardNavigationRequested;

    internal bool KeyboardNavigationRequested
    {
        get => _keyboardNavigationRequested;
        set => _keyboardNavigationRequested = value;
    }

    // Only the rendering thread reads the effective policy. The overlay captures
    // it before dispatching input; attached hosts capture it before drawing.
    internal bool KeyboardNavigation { get; private set; }

    internal bool CaptureKeyboardNavigation() => KeyboardNavigation = _keyboardNavigationRequested;

    public Textures.State Textures { get; } = new();

    public Fonts.State Fonts { get; } = new();

    public UiScale.State Scale { get; } = new();

    public Notifications.State Notices { get; } = new();

    public Faults.State Faults { get; } = new();

    public LaniakeaContext()
    {
        Faults.Notices = Notices;
        Sound.Failed = message => Notifications.Show(Notices, message, NoticeKind.Error);
        Dialog.Failed = error => Laniakea.Host.Faults.Report(Faults, "Picture picker", error);
    }

    public PictureDialog.State Dialog { get; } = new();

    /// <summary>Each animated value's current position, by id (<see cref="Anim"/>).</summary>
    public Dictionary<string, float> Animations { get; } = [];

    public MouseState Mouse { get; } = new();

    /// <summary>The theme's AnimationSpeed, set every frame.</summary>
    public float AnimationSpeed = Rendering.Anim.DefaultSpeed;

    /// <summary>Custom icons: name to picture file.</summary>
    public Dictionary<string, string> Icons { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Prefix of pictures copied next to the exe (from <see cref="Laniakea.RuntimeIdentity.PicturePrefix"/>).</summary>
    public string PicturePrefix = "app";

    /// <summary>Where picked pictures are copied (from <see cref="Laniakea.LaniakeaOptions.PictureFolder"/>).</summary>
    public string PictureFolder = AppContext.BaseDirectory;

    /// <summary>False stores the picked picture's full path instead of copying it.</summary>
    public bool StorePickedPictures = true;

    /// <summary>Where an early error goes when the app has no error sink yet.</summary>
    public string FallbackFolder = AppContext.BaseDirectory;

    public Laniakea.Audio.SoundPlayer Sound { get; } = new();

    // id + part strings, made once each (a control asks for the same ones every frame).
    private const int MaxIds = 8192;
    private readonly Dictionary<(string, string), string> _ids = [];

    /// <summary><paramref name="id"/> + <paramref name="part"/>, without making a new string every frame.</summary>
    public string Id(string id, string part)
    {
        if (part.Length == 0) return id;
        if (_ids.TryGetValue((id, part), out var joined)) return joined;
        // List items and dynamic panels can keep making new ids; cap the cache instead of growing forever.
        if (_ids.Count >= MaxIds) _ids.Clear();
        return _ids[(id, part)] = id + part;
    }

    /// <summary>True while the user types or sets a key (and, if the app asks, while the menu is open). Read from any thread.</summary>
    public volatile bool BindsPaused;

    /// <summary>
    /// False while a native picture picker suspends keys, or the configured
    /// target focus gate disallows them. Hold binds read it from any thread.
    /// </summary>
    public volatile bool KeysAllowed = true;

    private volatile int _menuKey, _panicKey;

    /// <summary>The menu and panic keys: never a bind's key, even one a file or config code brings.</summary>
    internal void ReserveKeys(Key menu, Key panic) => (_menuKey, _panicKey) = ((int)menu, (int)panic);

    /// <summary>True for the menu or panic key.</summary>
    internal bool IsReserved(Key key) => key != Key.None && ((int)key == _menuKey || (int)key == _panicKey);

    /// <summary>Reads a key's state for binds: the global key state (Windows). Tests put a fake keyboard here.</summary>
    public Func<Key, bool> IsKeyDown = Input.Keyboard.IsDown;

    // Render-thread only. The first GetAsyncKeyState read consumes a short tap;
    // all consumers in this frame must observe that same sampled value.
    private readonly byte[] _frameKeys = new byte[256];

    internal void BeginKeyFrame() => Array.Clear(_frameKeys);

    internal bool FrameKeyDown(Key key)
    {
        var index = (int)key;
        if ((uint)index >= _frameKeys.Length) return IsKeyDown(key);
        ref var state = ref _frameKeys[index];
        if (state == 0) state = IsKeyDown(key) ? (byte)2 : (byte)1;
        return state == 2;
    }

    /// <summary>The app's <c>ButtonPressed</c>, raised before a button's method runs.</summary>
    public Action<ButtonPress>? ButtonPressed;
    internal LaniakeaBridge? Bridge { get; set; }
}
