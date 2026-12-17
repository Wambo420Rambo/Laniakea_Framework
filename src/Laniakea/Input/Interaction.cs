using Laniakea.Rendering;

namespace Laniakea.Input;

/// <summary>
/// Menu-wide input state that controls share: the one open popup, the one
/// control capturing keys, the reserved keys, and change notifications.
/// </summary>
internal sealed class Interaction(Key menuKey, Key panicKey, Host.LaniakeaContext? context = null)
{
    /// <summary>
    /// The app this menu belongs to, fixed when the menu is made. Controls and popups
    /// reach their app's state through it instead of the ambient current context (F11).
    /// </summary>
    public Host.LaniakeaContext Context { get; } = context ?? Host.LaniakeaContext.Current;

    private bool _popupDrawn;

    /// <summary>Id of the control whose popup is open, or null.</summary>
    public string? PopupOwner { get; private set; }

    /// <summary>The highlighted row of an open dropdown/flags/text-list popup.</summary>
    public int PopupIndex { get; set; } = -1;

    /// <summary>How far the open popup's list is scrolled, in pixels.</summary>
    public float PopupScroll { get; set; }

    /// <summary>Where the last popup was placed after clamping to the screen (layout pixels; for tests).</summary>
    public Rect LastPopupBounds { get; set; }

    /// <summary>ImGui frame the popup opened on (that click must not close it again).</summary>
    public int PopupOpenedFrame { get; private set; }

    /// <summary>Id of the control capturing keys, or null.</summary>
    public string? CaptureOwner { get; private set; }

    /// <summary>A row the user right-clicked to set back to its default; handled once the frame is drawn.</summary>
    public Model.Row? ResetRequested { get; set; }

    /// <summary>
    /// True while a text field has the keyboard. Cleared at the start of each
    /// frame and set again by the active field, so it reads last frame's state
    /// before the menu is drawn (when the host checks the menu key).
    /// </summary>
    public bool Typing { get; set; }

    /// <summary>Id of the text field that had the keyboard last frame, or null (it draws its focus ring from this).</summary>
    public string? ActiveText { get; set; }

    /// <summary>Id of the open click-to-type box, or null. Its text, and whether it still needs the keyboard focus.</summary>
    public string? InlineOwner { get; private set; }
    public string InlineText { get; set; } = "";
    public bool InlineFocus { get; set; }
    public bool InlineSeenActive { get; set; }
    public int InlineFrames { get; set; }
    private bool _inlineDrawn;
    private bool _captureDrawn;

    public void StartInline(string owner, string text)
    {
        InlineOwner = owner;
        InlineText = text;
        InlineFocus = true;
        InlineSeenActive = false;
        InlineFrames = 0;
        _inlineDrawn = true;
    }

    public void EndInline() => InlineOwner = null;

    public void MarkInlineDrawn() => _inlineDrawn = true;

    public bool PopupOpen => PopupOwner is not null;
    public bool Capturing => CaptureOwner is not null;

    /// <summary>Raised when a control changed a setting, with its row (null if not known).</summary>
    public event Action<Model.Row?>? SettingsChanged;

    /// <summary>Raised when a <c>Ui</c> value widget changed: a value changed, but no tracked object was edited in place.</summary>
    public event Action? ValuesChanged;

    internal bool CanResetRows { get; set; } = true;

    public bool IsReserved(Key key) => key != Key.None && (key == menuKey || key == panicKey);

    public void OpenPopup(string owner, int frame)
    {
        PopupOwner = owner;
        PopupOpenedFrame = frame;
        PopupIndex = -1;
        PopupScroll = 0f;
        _popupDrawn = true;
    }

    public void ClosePopup() => PopupOwner = null;

    /// <summary>The owner drew its popup this frame.</summary>
    public void MarkPopupDrawn() => _popupDrawn = true;

    public void StartCapture(string owner)
    {
        CaptureOwner = owner;
        _captureDrawn = true;
    }

    public void StopCapture(string owner)
    {
        if (CaptureOwner == owner) CaptureOwner = null;
    }

    /// <summary>The capturing control drew this frame (so its capture survives EndFrame).</summary>
    public void MarkCaptureDrawn() => _captureDrawn = true;

    public void NotifyChanged(Model.Row? row) => SettingsChanged?.Invoke(row);

    /// <summary>A <c>Ui</c> value widget changed (no object edited in place): only value slots need a look.</summary>
    public void NotifyValuesChanged() => ValuesChanged?.Invoke();

    public void BeginFrame()
    {
        _popupDrawn = false;
        _inlineDrawn = false;
        _captureDrawn = false;
        Typing = false;
    }

    /// <summary>A popup, inline box or key capture whose control was not drawn this frame (page switched, scrolled away) ends.</summary>
    public void EndFrame()
    {
        if (PopupOpen && !_popupDrawn) ClosePopup();
        if (InlineOwner is not null && !_inlineDrawn) EndInline();
        if (CaptureOwner is not null && !_captureDrawn) CaptureOwner = null;
    }

    /// <summary>Menu hidden: close the popup and stop any key capture.</summary>
    public void Reset()
    {
        PopupOwner = null;
        CaptureOwner = null;
        Typing = false;
        ActiveText = null;
        InlineOwner = null;
    }
}
