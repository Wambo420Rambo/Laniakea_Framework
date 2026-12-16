using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using BepInEx;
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
    private bool _logTest;

    private void Awake()
    {
        Logger.LogInfo("Bridge Sample loaded; waiting for the companion menu. Start the sample menu if it is not running.");
        _link = LaniakeaLink.Connect("Sample");
        _link.Log += line => Logger.LogInfo(line);
        _link.MenuConnected += () =>
        {
            Logger.LogInfo("Menu connected.");
            ReportLogTest(_link.Get("LogTest", false)); // includes a saved value on startup or reconnect
        };
        _link.MenuLost += () =>
        {
            Logger.LogInfo("Menu lost: every feature is off.");
            GiveCursorBack();
            ReportLogTest(false);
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

        _link.Changed += (name, value) =>
        {
            if (name == "LogTest" && bool.TryParse(value, out var enabled))
                ReportLogTest(enabled);
        };

        // The [Button] method in the sample menu (Settings.TestNotification).
        _link.On("TestNotification", () => _link.Note("Hello from the game", LinkNotice.Success));
        StartPackagedMenuIfPresent();
    }

    private void StartPackagedMenuIfPresent()
    {
        const string menuName = "Laniakea.BepInEx.Menu";
        var menuFolder = Path.Combine(Paths.BepInExRootPath, menuName);
        var menuExe = Path.Combine(menuFolder, menuName + ".exe");
        if (!File.Exists(menuExe))
        {
            Logger.LogInfo("Packaged companion not found. If using the tutorial, start the menu manually; otherwise re-extract the full mod ZIP.");
            return;
        }

        try
        {
            using var game = Process.GetCurrentProcess();
            var gameExe = game.MainModule?.ModuleName;
            if (string.IsNullOrEmpty(gameExe))
            {
                Logger.LogWarning("Cannot identify the game executable. Start the companion menu manually with the game executable filename.");
                return;
            }

            using var menu = Process.Start(new ProcessStartInfo
            {
                FileName = menuExe,
                Arguments = "\"" + gameExe + "\"",
                WorkingDirectory = menuFolder,
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            if (menu is null)
                Logger.LogWarning("Could not start the packaged companion menu.");
            else
                Logger.LogInfo("Companion process started; waiting for the Bridge handshake.");
        }
        catch (Exception error) when (error is Win32Exception or IOException or
            UnauthorizedAccessException or InvalidOperationException)
        {
            Logger.LogError($"Could not start the companion menu ({error.GetType().Name}): {error.Message}");
        }
    }

    private void Update() => _link.Poll(); // callbacks run on this thread

    private void ReportLogTest(bool enabled)
    {
        if (enabled == _logTest) return;
        _logTest = enabled;
        Logger.LogInfo(enabled ? "Log test: ON" : "Log test: OFF");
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

    private void OnDestroy()
    {
        GiveCursorBack();
        _link.Dispose();
    }
}
