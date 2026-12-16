namespace Laniakea;

/// <summary>
/// A running menu, without its settings type: what <see cref="ILaniakeaAware"/>
/// settings get, so a <c>[Button]</c> method or a property can change or watch
/// a setting, take a snapshot, open a page, ask for confirmation, log, or close
/// the menu. <see cref="LaniakeaApp{TSettings}"/> is one.
/// </summary>
public interface ILaniakeaApp
{
    /// <summary>The app's log.</summary>
    LaniakeaLog Log { get; }

    /// <summary>Pages made from code.</summary>
    PageList Pages { get; }

    /// <summary>Floating panels.</summary>
    PanelList Panels { get; }

    /// <summary>Config codes.</summary>
    ConfigCodes Config { get; }

    /// <summary>Whether the menu is showing; setting it opens or closes the menu.</summary>
    bool Visible { get; set; }

    /// <summary>True between Start and the menu closing.</summary>
    bool IsRunning { get; }

    /// <summary>The link to a game mod, once <c>OpenBridge</c> was called; null before.</summary>
    LaniakeaBridge? Bridge { get; }

    /// <summary>Goes up by one for every setting that changes.</summary>
    long Version { get; }

    /// <summary>True when the settings class has the public parameterless constructor <see cref="Snapshot"/> needs.</summary>
    bool CanSnapshot { get; }

    /// <summary>A consistent copy of every setting.</summary>
    /// <exception cref="InvalidOperationException">The settings class has no public parameterless constructor.</exception>
    object Snapshot();

    /// <summary>Opens the menu on a page (and tab).</summary>
    void ShowPage(string page, string? tab = null);

    /// <summary>Changes one setting by its member name (nested cards use "Aim.Smooth").</summary>
    /// <exception cref="ArgumentException">Not an editable member of the menu, or the value doesn't fit its type.</exception>
    void Set(string member, object? value);

    /// <summary>Calls <paramref name="handler"/> whenever the named setting changes. Dispose the result to stop.</summary>
    /// <exception cref="ArgumentException">Not a saved row in the menu.</exception>
    IDisposable Watch(string member, Action<object?> handler);

    /// <summary>A value saved in the settings file without a field in the settings class.</summary>
    Saved<T> Saved<T>(string key, T defaultValue);

    /// <summary>A yes/no dialog; <paramref name="onYes"/> runs on the menu thread if the user agrees.</summary>
    void Confirm(string title, string message, Action onYes, string yes = "Yes", string no = "Cancel");

    /// <summary>A dialog you draw; call the second argument to close it.</summary>
    void ShowModal(string title, Action<Ui, Action> body);

    /// <summary>Closes the menu (and the overlay).</summary>
    void Stop();

    /// <summary>Raised for every setting that changes.</summary>
    event Action<SettingChange>? Changed;

    /// <summary>Raised once at the start, after the settings file was read (or there was none).</summary>
    event Action? Loaded;

    /// <summary>Raised on the menu thread at the start of every frame, before anything draws.</summary>
    event Action? Frame;

    /// <summary>Raised on the menu thread when the menu closes, before the settings are saved.</summary>
    event Action? Closing;

    /// <summary>Raised on the menu thread when a <c>[Button]</c> is clicked (or its hotkey pressed), before its method runs.</summary>
    event Action<ButtonPress>? ButtonPressed;

    /// <summary>Raised when the menu opens.</summary>
    event Action? Shown;

    /// <summary>Raised when the menu closes.</summary>
    event Action? Hidden;

    /// <summary>Raised when the target game's window appears.</summary>
    event Action? TargetFound;

    /// <summary>Raised when the target game's window goes away.</summary>
    event Action? TargetLost;
}

/// <summary>
/// Implement it on your settings class (or a nested settings object) to get
/// the running app, once, on the menu thread, before the first frame. Keep it
/// in a field; <c>[Button]</c> methods and properties can then use it.
/// <code>public sealed class Settings : ILaniakeaAware
/// {
///     private ILaniakeaApp? _app;
///     public void Attached(ILaniakeaApp app) => _app = app;
///
///     [Button] public void Wipe() =>
///         _app?.Confirm("Wipe", "Reset every setting?", () => ...);
/// }</code>
/// </summary>
public interface ILaniakeaAware
{
    /// <summary>Called once, on the menu thread, at the start of the first frame (before anything draws).</summary>
    void Attached(ILaniakeaApp app);
}

/// <summary>
/// A <c>[Button]</c> was clicked (or its hotkey pressed). Set <see cref="Handled"/>
/// to skip the button's own method (for example when a game mod runs it instead).
/// </summary>
public sealed class ButtonPress
{
    internal ButtonPress(string name, string label, bool forwardToBridge = true)
    {
        Name = name;
        Label = label;
        ForwardToBridge = forwardToBridge;
    }

    internal bool ForwardToBridge { get; }

    /// <summary>The method's name, with its card in front for a nested settings object ("Aim.Reset").</summary>
    public string Name { get; }

    /// <summary>The text on the button.</summary>
    public string Label { get; }

    /// <summary>Set to true to skip the button's method.</summary>
    public bool Handled { get; set; }
}
