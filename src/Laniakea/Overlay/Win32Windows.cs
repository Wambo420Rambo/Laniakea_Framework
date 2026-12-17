using System.Diagnostics;
using System.Runtime.InteropServices;
using Laniakea.Host;
using Laniakea.Rendering;
using static Laniakea.Overlay.Native;

namespace Laniakea.Overlay;

/// <summary>The real <see cref="IWindowSource"/>: asks Windows.</summary>
internal sealed class Win32Windows : IWindowSource
{
    private readonly HashSet<uint> _ids = [];
    private readonly char[] _className = new char[256];
    private IntPtr _best;
    private long _bestArea;
    private string? _wanted;
    private bool _showingOnly;

    // The largest visible top-level window of the process(es): the game's, not a launcher splash or a tool window.
    public IntPtr Find(string? name, int processId, string? windowClass, bool showingOnly = false)
    {
        _wanted = windowClass;
        _showingOnly = showingOnly;
        _ids.Clear();
        if (processId > 0) _ids.Add((uint)processId);
        if (name is not null)
            foreach (var process in Process.GetProcessesByName(name))
                using (process)
                    _ids.Add((uint)process.Id);
        if (_ids.Count == 0) return IntPtr.Zero;

        (_best, _bestArea) = (IntPtr.Zero, 0);
        var self = GCHandle.Alloc(this);
        try
        {
            unsafe
            {
                EnumWindows(&EachWindow, GCHandle.ToIntPtr(self));
            }
        }
        finally
        {
            self.Free();
        }

        return _best;
    }

    // Called by Windows: no exception may leave it (it would end the process).
    [UnmanagedCallersOnly]
    private static int EachWindow(IntPtr window, IntPtr self)
    {
        try
        {
            return ((Win32Windows)GCHandle.FromIntPtr(self).Target!).Each(window) ? 1 : 0;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    private bool Each(IntPtr window)
    {
        GetWindowThreadProcessId(window, out var id);
        if (!_ids.Contains(id) || !IsWindowVisible(window) || GetWindow(window, GW_OWNER) != IntPtr.Zero) return true;
        if (_wanted is null ? (GetWindowLong(window, GWL_EXSTYLE) & WS_EX_TOOLWINDOW) != 0 || IsConsole(window) : !IsClass(window, _wanted)) return true;
        if (_showingOnly && IsIconic(window)) return true;
        if (!GetClientRect(window, out var rect)) return true;
        var (width, height) = (rect.Right - rect.Left, rect.Bottom - rect.Top);
        if (_showingOnly && (width <= 0 || height <= 0)) return true;
        var area = (long)width * height + 1; // +1: a minimized game still counts at initial discovery
        if (area > _bestArea) (_best, _bestArea) = (window, area);
        return true;
    }

    // A mod loader's log console (BepInEx or any other loader) belongs to the game's process too: never the target.
    private bool IsConsole(IntPtr window) =>
        IsClass(window, "ConsoleWindowClass") || IsClass(window, "CASCADIA_HOSTING_WINDOW_CLASS"); // Windows Terminal

    private bool IsClass(IntPtr window, string name)
    {
        var length = GetClassNameW(window, _className, _className.Length);
        return _className.AsSpan(0, Math.Max(length, 0)).Equals(name, StringComparison.OrdinalIgnoreCase);
    }

    public bool TryGetClientArea(IntPtr window, out Rect area, out WindowVisibility visibility)
    {
        area = default;
        visibility = WindowVisibility.Visible;
        if (!IsWindow(window)) return false;
        if (IsIconic(window))
        {
            visibility = WindowVisibility.Minimized;
            return true;
        }
        if (!IsWindowVisible(window))
        {
            visibility = WindowVisibility.Hidden;
            return true;
        }

        var corner = new Point();
        if (!GetClientRect(window, out var rect) || !ClientToScreen(window, ref corner)) return false;
        area = new Rect(corner.X, corner.Y, rect.Right - rect.Left, rect.Bottom - rect.Top);
        return true;
    }

    public IntPtr Foreground() => GetForegroundWindow();

    public int ProcessOf(IntPtr window)
    {
        GetWindowThreadProcessId(window, out var id);
        return (int)id;
    }

    public void Activate(IntPtr window) => SetForegroundWindow(window);
}
