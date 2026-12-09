using System.Runtime.InteropServices;

namespace Laniakea.Host;

/// <summary>
/// Makes errors visible. A Laniakea UI app is a window app with no console, so an
/// exception would otherwise end it without a word: the details go to
/// <c>error.log</c> (placed like the settings file, see
/// <see cref="Persistence.DataFolder"/>), the app's <c>ErrorReported</c>
/// event hears of it, and, where <see cref="ErrorDialog"/> allows, a message
/// box says what happened.
/// </summary>
internal static partial class ErrorReport
{
    public const string FileName = "error.log";

    /// <summary>The environment variable that turns message boxes off.</summary>
    public const string DialogsVariable = "APP_NO_DIALOGS";

    /// <summary>A mistake in the settings class or the options (found at start-up), before any app exists.</summary>
    public static void SetupProblem(LaniakeaOptions options, Exception error)
    {
        var sink = new ErrorSink(options.Title, () => options.ErrorLogPath(), options.ErrorDialog,
            options.StorageFallbackFolder, options.DialogsVariable);
        sink.Fatal(error, "The menu can't start:\n\n" + error.Message);
    }

    /// <summary>A crash outside a running app (an <c>OnClose</c> that throws after setup failed).</summary>
    public static void Crash(LaniakeaOptions options, Exception error) =>
        new ErrorSink(options.Title, () => options.ErrorLogPath(), options.ErrorDialog,
            options.StorageFallbackFolder, options.DialogsVariable).Fatal(error, CrashText(error));

    /// <summary>The text for a crash while running.</summary>
    public static string CrashText(Exception error) =>
        $"The menu stopped because of an error:\n\n{error.GetType().Name}: {error.Message}";

    /// <summary>Writes <paramref name="error"/> to <paramref name="path"/> (or, failing that, the per-user file); the file written, or null.</summary>
    public static string? TryWriteLog(string? path, Exception error, string? fallbackFolder = null) =>
        (path is null ? null : TryWrite(path, error))
        ?? TryWrite(Path.Combine(fallbackFolder ?? DefaultFallbackFolder, FileName), error);

    private static string DefaultFallbackFolder
    {
        get
        {
            var name = Path.GetFileNameWithoutExtension(Environment.ProcessPath);
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                string.IsNullOrWhiteSpace(name) ? "app" : name);
        }
    }

    /// <summary>True when message boxes are allowed at all (Windows, and the dialogs variable isn't 1).</summary>
    public static bool DialogsAllowed => OperatingSystem.IsWindows()
        && !Blocked(DialogsVariable);

    /// <summary>True when <paramref name="variable"/> allows dialogs.</summary>
    public static bool DialogsAllowedFor(string variable) => OperatingSystem.IsWindows()
        && !Blocked(variable);

    private static bool Blocked(string variable) => Environment.GetEnvironmentVariable(variable) == "1";

    public static void ShowDialog(string title, string message) =>
        _ = MessageBoxW(IntPtr.Zero, message, title, MB_OK | MB_ICONERROR | MB_TOPMOST);

    // Logging must never hide the original error, so failures here are ignored.
    private static string? TryWrite(string path, Exception error)
    {
        try
        {
            // Appends, so an earlier crash isn't lost; starts over past 1 MB.
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (File.Exists(path) && new FileInfo(path).Length > 1_000_000) File.Delete(path);
            File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\n{error}\n\n");
            return path;
        }
        catch
        {
            return null;
        }
    }

    private const uint MB_OK = 0x0;
    private const uint MB_ICONERROR = 0x10;
    private const uint MB_TOPMOST = 0x40000;

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBoxW(IntPtr owner, string text, string caption, uint type);
}
