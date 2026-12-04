using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Candy.Web;

/// <summary>Places the WebView2 host in physical client coordinates of the SDL window.</summary>
internal static class PlayerSurfaceHost
{
    private const int windowStyle = -16;
    private const int child = 0x40000000;
    private const int clipChildren = 0x02000000;
    private const int clipSiblings = 0x04000000;
    private const int popup = unchecked((int)0x80000000);
    private const int appWindow = 0x00040000;

    public static bool IsValidParent(nint window) => window != 0 && IsWindow(window) && GetAncestor(window, 2) == window;

    public static void Attach(CreateParams parameters, nint parent)
    {
        parameters.Parent = parent;
        parameters.Style = (parameters.Style & ~popup) | child | clipChildren | clipSiblings;
        parameters.ExStyle &= ~appWindow;
    }

    public static void ClipChildWindows(nint parent)
    {
        // The SDL OpenGL surface must clip the child HWND so presenting a frame cannot cover it.
        int style = GetWindowLong(parent, windowStyle);
        if ((style & clipChildren) != 0) return;
        if (SetWindowLong(parent, windowStyle, style | clipChildren) == 0 && Marshal.GetLastPInvokeError() != 0)
            throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    public static void Place(nint window, int x, int y, int width, int height)
    {
        const uint noActivate = 0x0010;
        if (!SetWindowPos(window, 0, x, y, width, height, noActivate))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    public static void RestoreParentFocus(nint parent, nint childWindow)
    {
        // A command or sign-in redirect may finish after the user switched applications.
        // Inspect the foreground input queue since a Chromium descendant can own focus.
        if (GetForegroundWindow() != parent) return;
        var info = new GuiThreadInfo { Size = (uint)Marshal.SizeOf<GuiThreadInfo>() };
        if (GetGUIThreadInfo(0, ref info) && (info.Focus == childWindow || IsChild(childWindow, info.Focus)))
            SetFocus(parent);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        public uint Size, Flags;
        public nint Active, Focus, Capture, MenuOwner, MoveSize, Caret;
        public int CaretLeft, CaretTop, CaretRight, CaretBottom;
    }

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool GetGUIThreadInfo(uint threadId, ref GuiThreadInfo info);

    [DllImport("user32.dll")]
    private static extern bool IsChild(nint parent, nint window);

    [DllImport("user32.dll")]
    private static extern nint SetFocus(nint window);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint window);

    [DllImport("user32.dll")]
    private static extern nint GetAncestor(nint window, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static extern int GetWindowLong(nint window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static extern int SetWindowLong(nint window, int index, int value);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);
}
