using System.Runtime.InteropServices;
using osu.Framework;
using osu.Framework.Platform;

namespace Candy.Desktop;

internal static class Program
{
    public const string WindowTitle = "Candy — YouTube Music Player";

    [STAThread]
    private static void Main()
    {
        // One player per desktop session keeps the audio output and listening history in sync.
        using var instance = OperatingSystem.IsWindows() ? new Mutex(false, @"Local\Candy.Desktop.MusicPlayer") : null;
        if (instance != null)
        {
            bool ownsMutex;
            try { ownsMutex = instance.WaitOne(0); }
            catch (AbandonedMutexException) { ownsMutex = true; }
            if (!ownsMutex)
            {
                var window = FindWindow(null, WindowTitle);
                if (window != IntPtr.Zero)
                {
                    if (IsIconic(window)) ShowWindow(window, 9);
                    SetForegroundWindow(window);
                }
                return;
            }
        }

        using GameHost host = Host.GetSuitableDesktopHost("Candy", new HostOptions
        {
            FriendlyGameName = WindowTitle,
            BypassCompositor = false,
        });
        using var game = new CandyGame();
        try { host.Run(game); }
        finally { instance?.ReleaseMutex(); }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindWindowW")]
    private static extern IntPtr FindWindow(string? className, string title);
    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);
}
