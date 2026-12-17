using System.Collections.Concurrent;
using ImGuiNET;
using Laniakea.Builtin;
using Laniakea.Input;
using Laniakea.Model;
using Laniakea.Persistence;
using Laniakea.Rendering;
using Laniakea.Shell;

namespace Laniakea.Host;

/// <summary>
/// Everything Laniakea UI does each frame, whatever runs ImGui: the menu and panic
/// keys, binds and hotkeys, your <c>OnDraw</c>, the watermark, the menu and
/// notifications, and change reports. <see cref="Overlay.LaniakeaOverlay"/> drives it for
/// Laniakea UI's own overlay; <see cref="LaniakeaFrame"/> for your own ImGui program.
/// </summary>
internal sealed partial class MenuRuntime
{
    private readonly LaniakeaOptions _options;
    private readonly Interaction _interaction;
    private readonly KeyWatcher _menuKey;
    private readonly KeyWatcher _panicKey;
    private readonly SettingsFile _file;
    private readonly MenuPages? _pages;
    private readonly Skin _skin;
    private readonly ChangeTracker _changes;
    private readonly ConcurrentQueue<Action> _posted;
    private readonly MenuModel _model;
    private readonly List<Row> _bindRows = [];
    private readonly List<Row> _hotkeyRows = [];
    private readonly HashSet<Row> _listRows = [];
    private readonly HashSet<Row> _seenListRows = [];
    private readonly List<Lists.IListItemSource> _listSources = [];
    private readonly TextCache<(int, int, int, int)> _watermarkText = new(Watermark.Details);
    private readonly FrameTimer _times = new();
    private readonly Panels.PanelHost _panels;
    private readonly Func<bool> _drawingStopped;
    private bool _editedUnknown;
    private bool _editedValues;
    private bool _wasVisible;
    private readonly ILaniakeaBackend _backend;

    public MenuRuntime(MenuSetup setup, LaniakeaOptions options, SettingsFile file, ILaniakeaBackend backend, ConcurrentQueue<Action>? posted = null)
    {
        _backend = backend;
        Context = setup.Context;
        _changes = setup.Changes;
        _posted = posted ?? new ConcurrentQueue<Action>();
        _model = setup.Model;
        foreach (var row in setup.Model.AllRows)
            if (row.Control is Lists.IListItemSource source)
                _listSources.Add(source);
        _options = options;
        RebuildTickRows();
        _file = file;
        _pages = setup.Pages;
        _skin = setup.Skin;
        _interaction = new Interaction(options.MenuKey, options.PanicKey, setup.Context) { CanResetRows = CanResetRows(options, file) };
        _interaction.SettingsChanged += row =>
        {
            MarkEdited(row);
            file.MarkChanged(Environment.TickCount64);
        };
        _interaction.ValuesChanged += () =>
        {
            _editedValues = true; // a Ui value widget: check value slots, not every object's JSON
            file.MarkChanged(Environment.TickCount64);
        };
        Menu = new MenuWindow(setup.Model, options, _interaction, file, _skin, () => backend.DpiScale);
        _panels = new Panels.PanelHost(file.Panels, file.Values, _skin, _interaction, _pages);
        _drawingStopped = () => _shutdown;
        _wasVisible = Menu.Visible;
        _menuKey = new KeyWatcher(options.MenuKey);
        _panicKey = new KeyWatcher(options.PanicKey);
        if (_pages is null) ApplyStartValues();
    }

    /// <summary>
    /// An exception thrown while drawing (for example by a custom control).
    /// The backend is closed and <see cref="LaniakeaMenu.Run"/> reports it.
    /// </summary>
    public Exception? Error { get; private set; }

    /// <summary>Whether the menu is showing (the overlay itself stays up either way).</summary>
    public bool MenuVisible => Menu.Visible;

    /// <summary>Raised on the render thread when the menu is shown (true) or hidden (false).</summary>
    public event Action<bool>? VisibilityChanged;

    /// <summary>Raised every frame after posted work runs, before anything draws.</summary>
    public event Action? FrameStarted;

    internal MenuWindow Menu { get; }

    /// <summary>The menu's shared popup, focus and reset state (for tests).</summary>
    internal Interaction Interaction => _interaction;

    /// <summary>This app's state: pictures, fonts, scale, notifications. Made current at the start of every frame.</summary>
    public LaniakeaContext Context { get; }


}
