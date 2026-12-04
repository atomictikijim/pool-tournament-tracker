# Pin-AppWindow.ps1 - dot-source this at the top of any PowerShell call that captures or clicks:
#
#   . "<repo>\.claude\skills\run-app\scripts\Pin-AppWindow.ps1"
#   $main = Pin-AppWindow -Title 'Pool Tournament Manager' -Width 1200 -Height 700
#   # screenshot $main.Left,$main.Top,$main.Width,$main.Height at 1:1, then a click at
#   # (screenshot x + $main.Left, screenshot y + $main.Top) in physical pixels
#
# Why (NOTES.md, "Driving the app with synthetic mouse clicks" -> the 2026-12-04 addenda):
# MainWindowHandle can answer with the Display window, a move can silently not take, and the pin is
# the origin every click is computed from - so match the exact title, restore first, verify the rect.
# The function then waits a moment: a click fired right after the pin was swallowed by the window
# still settling, so the settle belongs here rather than in every caller.
#
# Load-time side effects are deliberate and kept to two: SetProcessDPIAware() (it must run before any
# GDI/cursor call in the process, which is why it is not inside a function) and one Add-Type.

if (-not ('PtmWindowApi' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class PtmWindowApi
{
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int maxCount);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
}
'@
}

[void][PtmWindowApi]::SetProcessDPIAware()

$script:PtmMainWindowTitle = 'Pool Tournament Manager'
$script:PtmDisplayWindowTitle = 'Pool Tournament Manager - Display'

# Visible top-level windows that carry a title, in enumeration order. Both lookups build on this.
function Get-AppWindowList {
    $windows = New-Object System.Collections.Generic.List[object]
    $callback = [PtmWindowApi+EnumWindowsProc]{
        param([IntPtr]$hWnd, [IntPtr]$lParam)
        if ([PtmWindowApi]::IsWindowVisible($hWnd)) {
            $buffer = New-Object System.Text.StringBuilder 512
            [void][PtmWindowApi]::GetWindowText($hWnd, $buffer, $buffer.Capacity)
            $text = $buffer.ToString()
            if ($text) { $windows.Add([pscustomobject]@{ Handle = $hWnd; Title = $text }) }
        }
        return $true
    }
    [void][PtmWindowApi]::EnumWindows($callback, [IntPtr]::Zero)
    return $windows.ToArray()
}

function Get-AppWindowTitle {
    return (Get-AppWindowList | ForEach-Object { $_.Title })
}

# Exact, case-sensitive title match. Never substitute (Get-Process ...).MainWindowHandle here: with
# the Display window open it answers with the Display.
function Get-AppWindowHandle {
    param([Parameter(Mandatory = $true)][string]$Title)

    $windows = @(Get-AppWindowList)
    $match = $windows | Where-Object { $_.Title -ceq $Title } | Select-Object -First 1
    if (-not $match) {
        # Name the app's own windows and count the rest: the full desktop title list is the user's
        # private browser and mail windows, so it never goes into an error message.
        $appTitles = @($windows | Where-Object { $_.Title.StartsWith($script:PtmMainWindowTitle, 'Ordinal') } |
                       Select-Object -ExpandProperty Title -Unique)
        $hint = if ($appTitles.Count -gt 0) {
            "Windows open in this app: " + (($appTitles | ForEach-Object { "'$_'" }) -join ', ')
        } else {
            "No window starting with '$script:PtmMainWindowTitle' is open - is the app running?"
        }
        throw "No visible window titled '$Title' (titles match exactly; the second screen is '$script:PtmDisplayWindowTitle'). $hint ($($windows.Count) titled windows visible in total.)"
    }
    return $match.Handle
}

# Restore -> move -> topmost, read the rect back and throw if it did not take, then let the window
# settle so the next click lands. Returns the rect the caller should capture and compute clicks from.
function Pin-AppWindow {
    param(
        [string]$Title = $script:PtmMainWindowTitle,
        [int]$X = 26,
        [int]$Y = 26,
        [int]$Width = 1200,
        [int]$Height = 700
    )

    $settleMilliseconds = 1500
    $hWnd = Get-AppWindowHandle -Title $Title

    # SW_RESTORE first: a window still maximized or settling from its own show sequence ignores the
    # move, and the move reports success anyway.
    [void][PtmWindowApi]::ShowWindow($hWnd, 9)

    [void][PtmWindowApi]::SetWindowPos($hWnd, [IntPtr](-1), $X, $Y, $Width, $Height, 0x0004)  # HWND_TOPMOST, SWP_NOZORDER

    $rect = [PtmWindowApi+RECT]::new()
    $deadline = (Get-Date).AddMilliseconds($settleMilliseconds)
    do {
        Start-Sleep -Milliseconds 50
        [void][PtmWindowApi]::GetWindowRect($hWnd, [ref]$rect)
        $settled = ($rect.Left -eq $X) -and ($rect.Top -eq $Y) -and
                   (($rect.Right - $rect.Left) -eq $Width) -and (($rect.Bottom - $rect.Top) -eq $Height)
    } while (-not $settled -and (Get-Date) -lt $deadline)

    $actualWidth = $rect.Right - $rect.Left
    $actualHeight = $rect.Bottom - $rect.Top
    if (-not $settled) {
        $message = "Pin did not take for '$Title': asked for $X,$Y ${Width}x${Height}, " +
                   "window reads $($rect.Left),$($rect.Top) ${actualWidth}x${actualHeight} after " +
                   "$settleMilliseconds ms. Restore it (ShowWindow SW_RESTORE) and retry rather " +
                   "than reading coordinates off the intended rect."
        throw $message
    }

    # The rect can be right before the window is ready to route input: a click fired in the same breath
    # as the pin was swallowed and landed on the old tab (NOTES.md addendum 2). Settle here so a check
    # cannot forget it.
    Start-Sleep -Milliseconds 1000

    return [pscustomobject]@{
        Handle = $hWnd
        Title  = $Title
        Left   = $rect.Left
        Top    = $rect.Top
        Width  = $actualWidth
        Height = $actualHeight
    }
}
