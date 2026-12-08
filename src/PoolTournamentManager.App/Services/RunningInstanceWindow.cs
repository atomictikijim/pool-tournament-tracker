using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace PoolTournamentManager.App.Services;

/// <summary>
/// Brings the running copy's main window to the front when a second copy is started, so the launch
/// that just happened visibly lands on the window that already has the data.
/// </summary>
internal static class RunningInstanceWindow
{
    private const int SwRestore = 9;

    /// <summary>
    /// Focuses the main window of another process with this name. Best effort: if the window can't
    /// be found (the other copy is still starting, or the desktop refuses the hand-over) the caller
    /// still exits, which is what keeps the database single-writer.
    /// </summary>
    /// <param name="windowTitle">The main window's exact title. Matching the title rather than using
    /// <see cref="Process.MainWindowHandle"/> matters because the app has a second top-level window
    /// (the Display window); "main window" can answer with whichever of the two was last active.</param>
    public static void Focus(string processName, string windowTitle, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            foreach (var process in Process.GetProcessesByName(processName))
            {
                using (process)
                {
                    if (process.Id == Environment.ProcessId)
                    {
                        continue;
                    }

                    var handle = FindTopLevelWindow(process.Id, windowTitle);
                    if (handle != IntPtr.Zero)
                    {
                        Activate(handle);
                        return;
                    }
                }
            }

            if (DateTime.UtcNow >= deadline)
            {
                return;
            }

            Thread.Sleep(100);
        }
    }

    private static IntPtr FindTopLevelWindow(int processId, string title)
    {
        var found = IntPtr.Zero;
        EnumWindows((handle, _) =>
        {
            if (!IsWindowVisible(handle))
            {
                return true;
            }

            GetWindowThreadProcessId(handle, out var owner);
            if (owner != (uint)processId)
            {
                return true;
            }

            var text = new StringBuilder(256);
            GetWindowText(handle, text, text.Capacity);
            if (!string.Equals(text.ToString(), title, StringComparison.Ordinal))
            {
                return true;
            }

            found = handle;
            return false;
        }, IntPtr.Zero);

        return found;
    }

    private static void Activate(IntPtr handle)
    {
        if (IsIconic(handle))
        {
            _ = ShowWindow(handle, SwRestore);
        }

        // Windows only lets the foreground process hand focus over, and a copy started from Explorer
        // or a terminal isn't it, so attach to the foreground thread for the call. Without this the
        // window comes forward inactive and the next click can land on whatever had focus.
        var foreground = GetForegroundWindow();
        uint foregroundThread = foreground == IntPtr.Zero ? 0u : GetWindowThreadProcessId(foreground, out _);
        var currentThread = GetCurrentThreadId();
        if (foregroundThread != 0 && foregroundThread != currentThread)
        {
            _ = AttachThreadInput(currentThread, foregroundThread, true);
            _ = SetForegroundWindow(handle);
            _ = AttachThreadInput(currentThread, foregroundThread, false);
        }
        else
        {
            _ = SetForegroundWindow(handle);
        }
    }

    private delegate bool EnumWindowsProc(IntPtr handle, IntPtr parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr handle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr handle);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr handle, StringBuilder text, int count);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr handle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr handle, int command);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AttachThreadInput(uint attachThread, uint attachToThread, bool attach);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
