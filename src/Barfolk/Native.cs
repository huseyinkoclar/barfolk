using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Barfolk;

static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size, Time; }

    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(nint hwnd, StringBuilder text, int max);
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern nint GetWindowLongPtr(nint hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern nint SetWindowLongPtr(nint hwnd, int index, nint value);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint hwnd, out Rect rect);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindow(string? cls, string? title);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);

    /// <summary>Keep the window out of Alt+Tab and stop it from taking keyboard focus when clicked.</summary>
    public static void MakeOverlay(nint hwnd)
    {
        const int exStyle = -20;
        const long toolWindow = 0x80, noActivate = 0x08000000;
        SetWindowLongPtr(hwnd, exStyle, (nint)(GetWindowLongPtr(hwnd, exStyle) | toolWindow | noActivate));
    }

    // SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE
    public static void Move(nint hwnd, double x, double y) =>
        SetWindowPos(hwnd, 0, (int)Math.Round(x), (int)Math.Round(y), 0, 0, 0x0001 | 0x0004 | 0x0010);

    // HWND_TOPMOST with SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE
    public static void KeepOnTop(nint hwnd) => SetWindowPos(hwnd, -1, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);

    /// <summary>True while a full-screen app, game or presentation is up.</summary>
    public static bool FullScreenActive() => SHQueryUserNotificationState(out var s) == 0 && s is 2 or 3 or 4;

    /// <summary>
    /// Zoom floats its meeting controls in a window of this class only while you share your screen.
    /// Zoom documents no official way to ask, so an update of theirs could break this.
    /// </summary>
    public static bool SharingOnZoom() => FindWindow("ZPFloatToolbarClass", null) is not 0 and var w && IsWindowVisible(w);

    /// <summary>Whether the window in front fills a whole monitor, taskbar included.</summary>
    public static bool ForegroundFills(System.Drawing.Rectangle monitor) =>
        GetWindowRect(GetForegroundWindow(), out var r)
        && r.Left <= monitor.Left && r.Top <= monitor.Top && r.Right >= monitor.Right && r.Bottom >= monitor.Bottom;

    public static TimeSpan IdleTime()
    {
        var info = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };
        return GetLastInputInfo(ref info)
            ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.Time))
            : TimeSpan.Zero;
    }

    public static (string Process, string Title) Foreground()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == 0) return ("", "");
        GetWindowThreadProcessId(hwnd, out var pid);
        var title = new StringBuilder(256);
        GetWindowText(hwnd, title, title.Capacity);
        try
        {
            using var process = Process.GetProcessById((int)pid);
            return (process.ProcessName, title.ToString());
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return ("", ""); // it closed in between
        }
    }
}
