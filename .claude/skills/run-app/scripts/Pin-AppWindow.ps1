# Pin-AppWindow.ps1 - dot-source this at the top of any PowerShell call that captures or clicks.
#
#   . "<repo>\.claude\skills\run-app\scripts\Pin-AppWindow.ps1"
#   $main = Pin-AppWindow -Title 'Pool Tournament Manager' -Width 1200 -Height 700
#   # screenshot $main.Left,$main.Top,$main.Width,$main.Height at 1:1, then a click at
#   # (screenshot x + $main.Left, screenshot y + $main.Top) in physical pixels
#   $display = Pin-AppWindow -Title 'Pool Tournament Manager - Display' -X 1400 -Y 40
#
# Two traps this exists so nobody re-derives them by hand (NOTES.md, "Driving the app with
# synthetic mouse clicks" -> the 2026-12-04 addendum):
#
#   * (Get-Process PoolTournamentManager.App).MainWindowHandle is the process's first visible,
#     UNOWNED top-level window - which is the Display window once it is open. "Pin the main
#     window" then moves and measures the second screen. Match the title instead.
#   * MoveWindow can return without changing anything until ShowWindow(SW_RESTORE) has run, and
#     the pin is the origin every click is computed from, so the rect is read back and confirmed
#     here rather than trusted.
#
# Load-time side effects are deliberate and kept to two: SetProcessDPIAware() (it must run before
# any GDI/cursor call in the process, which is why it is not inside a function) and one Add-Type.
# Nothing else in the caller's session - no Set-StrictMode, no $ErrorActionPreference - is changed.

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

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
}
'@
}

[void][PtmWindowApi]::SetProcessDPIAware()

$script:PtmMainWindowTitle = 'Pool Tournament Manager'
$script:PtmDisplayWindowTitle = 'Pool Tournament Manager - Display'

# Every visible top-level window's title. Handy when a match fails, and for spotting a second
# window the app opened that a script was not expecting.
function Get-AppWindowTitle {
    param([switch]$IncludeHidden)

    $titles = New-Object System.Collections.Generic.List[string]
    $callback = [PtmWindowApi+EnumWindowsProc]{
        param([IntPtr]$hWnd, [IntPtr]$lParam)
        if ($IncludeHidden -or [PtmWindowApi]::IsWindowVisible($hWnd)) {
            $buffer = New-Object System.Text.StringBuilder 512
            [void][PtmWindowApi]::GetWindowText($hWnd, $buffer, $buffer.Capacity)
            $text = $buffer.ToString()
            if ($text) { $titles.Add($text) }
        }
        return $true
    }
    [void][PtmWindowApi]::EnumWindows($callback, [IntPtr]::Zero)
    return $titles.ToArray()
}

# Exact-title handle lookup. Never substitute (Get-Process ...).MainWindowHandle here: with the
# Display window open it answers with the Display.
function Get-AppWindowHandle {
    param([Parameter(Mandatory = $true)][string]$Title)

    $script:PtmFoundWindow = [IntPtr]::Zero
    $callback = [PtmWindowApi+EnumWindowsProc]{
        param([IntPtr]$hWnd, [IntPtr]$lParam)
        if (-not [PtmWindowApi]::IsWindowVisible($hWnd)) { return $true }
        $buffer = New-Object System.Text.StringBuilder 512
        [void][PtmWindowApi]::GetWindowText($hWnd, $buffer, $buffer.Capacity)
        if ($buffer.ToString() -ceq $Title) {
            $script:PtmFoundWindow = $hWnd
            return $false   # stop enumerating on the first exact match
        }
        return $true
    }
    [void][PtmWindowApi]::EnumWindows($callback, [IntPtr]::Zero)

    if ($script:PtmFoundWindow -eq [IntPtr]::Zero) {
        $seen = (Get-AppWindowTitle | Sort-Object -Unique) -join '; '
        throw "No visible window titled '$Title' (titles match exactly; the second screen is '$script:PtmDisplayWindowTitle'). Visible windows: $seen"
    }
    return $script:PtmFoundWindow
}

# Restore -> move -> topmost, then read the rect back and throw if it did not take. Returns the
# rect the caller should capture and compute clicks from.
function Pin-AppWindow {
    [CmdletBinding()]
    param(
        [string]$Title = $script:PtmMainWindowTitle,
        [int]$X = 26,
        [int]$Y = 26,
        [int]$Width = 1200,
        [int]$Height = 700,
        [switch]$NotTopMost,
        [int]$SettleMilliseconds = 1500
    )

    $hWnd = Get-AppWindowHandle -Title $Title

    # SW_RESTORE first: a window still maximized or settling from its own show sequence ignores the
    # move, and MoveWindow reports success anyway.
    [void][PtmWindowApi]::ShowWindow($hWnd, 9)

    $insertAfter = if ($NotTopMost) { [IntPtr](-2) } else { [IntPtr](-1) }   # HWND_NOTOPMOST / HWND_TOPMOST
    [void][PtmWindowApi]::SetWindowPos($hWnd, $insertAfter, $X, $Y, $Width, $Height, 0x0004)  # SWP_NOZORDER

    $rect = [PtmWindowApi+RECT]::new()
    $deadline = (Get-Date).AddMilliseconds($SettleMilliseconds)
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
                   "$SettleMilliseconds ms. Restore it (ShowWindow SW_RESTORE) and retry rather " +
                   "than reading coordinates off the intended rect."
        throw $message
    }

    return [pscustomobject]@{
        Handle = $hWnd
        Title  = $Title
        Left   = $rect.Left
        Top    = $rect.Top
        Width  = $actualWidth
        Height = $actualHeight
        Right  = $rect.Right
        Bottom = $rect.Bottom
    }
}
