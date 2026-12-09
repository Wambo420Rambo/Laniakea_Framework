using BepInEx;
using BepInEx.Logging;
using UnityEngine;
using Laniakea.Bridge;

namespace BepInEx.Sample;

/// <summary>
/// A minimal game-side plugin: connect once, poll every frame, read the menu's
/// settings and run its buttons, and free the mouse while the menu is open. The
/// menu side is a Laniakea UI overlay with <c>menu.OpenBridge("Sample")</c>.
/// </summary>
[BepInPlugin("bepinex.sample", "Bridge Sample", "1.0.0")]
public sealed class Plugin : BaseUnityPlugin
{
    private LaniakeaLink _link = null!;
    private CursorLockMode _lockBefore;
    private bool _visibleBefore;
    private bool _cursorFreed;

    private void Awake()
    {
        _link = LaniakeaLink.Connect("Sample");
        _link.MenuConnected += () => Logger.LogInfo("Menu connected.");
        _link.MenuLost += () =>
        {
            Logger.LogInfo("Menu lost: every feature is off.");
            GiveCursorBack();
        };
        _link.MenuToggled += open =>
        {
            if (!open)
            {
                GiveCursorBack();
                return;
            }

            if (_cursorFreed) return;
            _lockBefore = Cursor.lockState;
            _visibleBefore = Cursor.visible;
            _cursorFreed = true;
        };
        _link.CallbackFailed += error => Logger.LogError($"A menu callback failed: {error}");

        // The [Button] method in the sample menu (Settings.TestNotification).
        _link.On("TestNotification", () => _link.Note("Hello from the game", LinkNotice.Success));
    }

    private void Update()
    {
        _link.Poll(); // callbacks run on this thread

        // Safe by default: while no menu is connected every Get returns its fallback.
        var enabled = _link.Get("Enabled", false);
        var fov = _link.Get("Fov", 0f);
        var trigger = _link.GetBind("TriggerKey", new LinkBind("None", LinkBindMode.Off));
        _ = (enabled, fov, trigger);
    }

    // Many games lock and hide the mouse every frame (first-person cameras). While the
    // menu is open the plugin frees it again after the game's own Update, so the user
    // can click the menu. Pausing the game here (Time.timeScale = 0) works the same way.
    private void LateUpdate()
    {
        if (!_cursorFreed) return;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void GiveCursorBack()
    {
        if (!_cursorFreed) return;
        _cursorFreed = false;
        Cursor.lockState = _lockBefore;
        Cursor.visible = _visibleBefore;
    }

    private void OnDestroy() => _link.Dispose();
}
