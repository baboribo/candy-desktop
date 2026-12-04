using System;
using System.Runtime.InteropServices;
using System.Threading;

// Shared by the packaged desktop smoke test and the controlled WebView2 transport fixture.
public static class CandyWindowProbe
{
    private delegate bool EnumWindowProc(IntPtr hwnd, IntPtr data);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowProc callback, IntPtr data);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr parent, EnumWindowProc callback, IntPtr data);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint process);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetParent(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out Rect bounds);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hwnd, out Rect bounds);

    [DllImport("user32.dll")]
    private static extern bool ScreenToClient(IntPtr hwnd, ref Point point);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessageW(IntPtr hwnd, uint message, UIntPtr key, IntPtr flags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SendMessageTimeoutW(IntPtr window, uint message, UIntPtr key, IntPtr flags,
        uint options, uint timeoutMs, out UIntPtr result);

    [DllImport("user32.dll")]
    public static extern bool PrintWindow(IntPtr window, IntPtr destination, uint flags);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKeyW(uint key, uint map);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    public static IntPtr FindChild(IntPtr parent, uint process)
    {
        IntPtr result = IntPtr.Zero;
        EnumChildWindows(parent, (hwnd, data) =>
        {
            GetWindowThreadProcessId(hwnd, out var owner);
            if (owner != process || GetParent(hwnd) != parent) return true;
            result = hwnd;
            return false;
        }, IntPtr.Zero);
        return result;
    }

    public static bool HasVisibleTopLevel(uint process)
    {
        bool visible = false;
        EnumWindows((hwnd, data) =>
        {
            GetWindowThreadProcessId(hwnd, out var owner);
            visible = owner == process && IsWindowVisible(hwnd);
            return !visible;
        }, IntPtr.Zero);
        return visible;
    }

    public static bool MatchesBounds(IntPtr parent, IntPtr child, int x, int y, int width, int height)
    {
        if (GetParent(child) != parent || !GetWindowRect(child, out var bounds)) return false;
        var corner = new Point { X = bounds.Left, Y = bounds.Top };
        return ScreenToClient(parent, ref corner) && corner.X == x && corner.Y == y
            && bounds.Right - bounds.Left == width && bounds.Bottom - bounds.Top == height;
    }

    public static bool IsVisibleMediaDock(IntPtr parent, IntPtr child)
    {
        if (child == IntPtr.Zero || !IsWindowVisible(child) || GetParent(child) != parent ||
            !GetClientRect(parent, out var client) || !GetWindowRect(child, out var bounds)) return false;
        var origin = new Point { X = bounds.Left, Y = bounds.Top };
        if (!ScreenToClient(parent, ref origin)) return false;
        int width = bounds.Right - bounds.Left, height = bounds.Bottom - bounds.Top;
        return width >= 198 && height >= 198 && origin.X >= 0 && origin.Y > client.Bottom / 3 &&
            origin.X + width <= client.Right && origin.Y + height <= client.Bottom &&
            width < client.Right * 0.65 && height < client.Bottom * 0.65;
    }

    public static int[] ClientSize(IntPtr window)
    {
        if (!GetClientRect(window, out var bounds)) throw new InvalidOperationException("Cannot measure the Candy window.");
        return new[] { bounds.Right, bounds.Bottom };
    }

    // Dispatch keyboard shortcuts directly to the SDL WndProc. TranslateMessage uses the
    // OS hardware modifier state for posted messages and can inject a stray printable
    // 'v', 'a' or 'c' into the text field while an unattended test sends Ctrl shortcuts.
    public static void PressShortcut(IntPtr window, int key)
    {
        SendKey(window, 17, true, true);
        SendKey(window, key, true, true);
        Thread.Sleep(75);
        SendKey(window, key, false, true);
        SendKey(window, 17, false, true);
    }

    public static void PressKeys(IntPtr window, params int[] keys)
    {
        foreach (var key in keys) SendKey(window, key, true);
        Thread.Sleep(75);
        for (int i = keys.Length - 1; i >= 0; --i) SendKey(window, keys[i], false);
    }

    private static void SendKey(IntPtr window, int key, bool down, bool synchronous = false)
    {
        int scan = (int)MapVirtualKeyW((uint)key, 0) << 16;
        int flags = scan | 1 | (down ? 0 : unchecked((int)0xc0000000));
        uint message = down ? 0x100u : 0x101u;
        bool sent = synchronous
            ? SendMessageTimeoutW(window, message, (UIntPtr)(uint)key, (IntPtr)flags, 2, 2000, out _) != IntPtr.Zero
            : PostMessageW(window, message, (UIntPtr)(uint)key, (IntPtr)flags);
        if (!sent)
            throw new InvalidOperationException("Could not deliver keyboard input to Candy.");
    }
}
