# Pin-AppWindow.ps1 - dot-source this at the top of any PowerShell call that captures or clicks:
#
#   . "<repo>\.claude\skills\run-app\scripts\Pin-AppWindow.ps1"
#   $main = Pin-AppWindow -Title 'Pool Tournament Manager' -Width 1200 -Height 700
#   Save-AppWindowScreenshot $main 'screenshots\.tmp\main.png'   # 1:1, the pin's own rect
#   Invoke-AppClick $main 198 114                                 # the pixel just measured
#   Wait-AppWindow 'Pool Tournament Manager - Display'            # instead of a polling loop
#
# Why (NOTES.md, "Driving the app with synthetic mouse clicks" -> the 2026-12-04 addenda):
# MainWindowHandle can answer with the Display window, a move can silently not take, and the pin is
# the origin every click is computed from - so match the exact title, restore first, verify the rect.
# The function then waits a moment: a click fired right after the pin was swallowed by the window
# still settling, so the settle belongs here rather than in every caller. Clicks use the pinned
# object as their origin for the same reason, so a check never pastes its own Add-Type/mouse_event.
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
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT point);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, IntPtr extraInfo);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT point);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int index);

    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X; public int Y; }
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

# Wait for a window to appear (the Display after "Open Display Window", or the app after launch) and
# hand back its handle, or throw naming the app's open windows. Saves every check writing its own
# Get-AppWindowTitle polling loop.
function Wait-AppWindow {
    param(
        [string]$Title = $script:PtmMainWindowTitle,
        [int]$TimeoutSeconds = 10
    )

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    do {
        $windows = @(Get-AppWindowList)
        $match = $windows | Where-Object { $_.Title -ceq $Title } | Select-Object -First 1
        if ($match) { return $match }
        Start-Sleep -Milliseconds 200
    } while ((Get-Date) -lt $deadline)

    # Same privacy rule as the lookup: name this app's windows, never the user's desktop.
    $appTitles = @($windows | Where-Object { $_.Title.StartsWith($script:PtmMainWindowTitle, 'Ordinal') } |
                   Select-Object -ExpandProperty Title -Unique)
    $hint = if ($appTitles.Count -gt 0) {
        "Windows open in this app: " + (($appTitles | ForEach-Object { "'$_'" }) -join ', ')
    } else {
        "No window starting with '$script:PtmMainWindowTitle' is open - is the app running?"
    }
    throw "No visible window titled '$Title' appeared within $TimeoutSeconds s. $hint"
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

    # No SWP_NOZORDER here: that flag makes Windows ignore the insertAfter argument, which is the
    # HWND_TOPMOST request - so the window stayed non-topmost and only looked pinned while it happened
    # to be in front. Ask for topmost for real, then verify it below.
    [void][PtmWindowApi]::SetWindowPos($hWnd, [IntPtr](-1), $X, $Y, $Width, $Height, 0)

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

    # A click goes to whatever sits at the screen point, so the pin only protects it if the window really
    # is topmost. Check the extended style rather than trusting the SetWindowPos call.
    $exStyle = [PtmWindowApi]::GetWindowLong($hWnd, -20)   # GWL_EXSTYLE
    if (($exStyle -band 0x00000008) -eq 0) {               # WS_EX_TOPMOST
        throw "Pin did not make '$Title' topmost (ex-style 0x$($exStyle.ToString('X'))), so a click at its coordinates could land on another window."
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

# Click at a point on a pinned window, given the pixel you measured on its 1:1 screenshot. The pin
# object is the origin, so a click cannot drift from the rect the screenshot came from; a point
# outside that rect throws instead of clicking whatever else is at those screen coordinates (which
# is what a screen coordinate, or a point from the other window, would otherwise hit).
function Invoke-AppClick {
    param(
        [Parameter(Mandatory = $true)][pscustomobject]$Window,
        [Parameter(Mandatory = $true)][int]$X,
        [Parameter(Mandatory = $true)][int]$Y
    )

    if ($X -lt 0 -or $Y -lt 0 -or $X -ge $Window.Width -or $Y -ge $Window.Height) {
        $message = "Click $X,$Y is outside pinned '$($Window.Title)' ($($Window.Width)x$($Window.Height)). " +
                   "Pass the screenshot pixel measured from the window's top-left, not a screen coordinate."
        throw $message
    }

    # Dot-sourcing made this process DPI-aware, so the cursor moves in the screenshot's physical
    # pixels and the window's rect is the only offset needed.
    $screenX = $Window.Left + $X
    $screenY = $Window.Top + $Y

    $previous = [PtmWindowApi+POINT]::new()
    [void][PtmWindowApi]::GetCursorPos([ref]$previous)
    if (-not [PtmWindowApi]::SetCursorPos($screenX, $screenY)) {
        throw "Could not move the cursor to $screenX,$screenY."
    }

    # Refuse rather than press on whatever happens to be there: if the app lost the front since the pin,
    # this click would land on the user's browser or mail window. A window of the pinned process (a
    # combo popup, the other screen) is fine; any other process is not.
    $point = [PtmWindowApi+POINT]::new()
    $point.X = $screenX
    $point.Y = $screenY
    $under = [PtmWindowApi]::WindowFromPoint($point)
    $underProcess = [uint32]0
    $pinnedProcess = [uint32]0
    [void][PtmWindowApi]::GetWindowThreadProcessId($under, [ref]$underProcess)
    [void][PtmWindowApi]::GetWindowThreadProcessId($Window.Handle, [ref]$pinnedProcess)
    if ($under -eq [IntPtr]::Zero -or $underProcess -ne $pinnedProcess) {
        # A refused click changes nothing, cursor included.
        [void][PtmWindowApi]::SetCursorPos($previous.X, $previous.Y)
        $who = if ($under -eq [IntPtr]::Zero) { 'no window' } else { "a window of another process (pid $underProcess)" }
        $message = "Refusing to click $screenX,${screenY}: $who is under the cursor, not pinned " +
                   "'$($Window.Title)' (pid $pinnedProcess). Pin it again (Pin-AppWindow) so it is topmost, then retry."
        throw $message
    }

    [PtmWindowApi]::mouse_event(0x0002, 0, 0, 0, [IntPtr]::Zero)   # LEFTDOWN
    Start-Sleep -Milliseconds 40
    [PtmWindowApi]::mouse_event(0x0004, 0, 0, 0, [IntPtr]::Zero)   # LEFTUP

    return [pscustomobject]@{ X = $screenX; Y = $screenY }
}

# Capture a pinned window at 1:1 into $Path (PNG). The pin's rect is the capture rect, so a pixel read
# off the image is already the window-relative point Invoke-AppClick wants: no offset arithmetic and
# no Graphics.CopyFromScreen block of the caller's own.
function Save-AppWindowScreenshot {
    param(
        [Parameter(Mandatory = $true)][pscustomobject]$Window,
        [Parameter(Mandatory = $true)][string]$Path
    )

    # Re-read the rect: a window that moved or resized since the pin would save an image whose
    # coordinates no longer line up with the pin every click is computed from.
    $rect = [PtmWindowApi+RECT]::new()
    [void][PtmWindowApi]::GetWindowRect($Window.Handle, [ref]$rect)
    $width = $rect.Right - $rect.Left
    $height = $rect.Bottom - $rect.Top
    $moved = ($rect.Left -ne $Window.Left) -or ($rect.Top -ne $Window.Top) -or
             ($width -ne $Window.Width) -or ($height -ne $Window.Height)
    if ($moved) {
        $message = "'$($Window.Title)' moved since it was pinned: pinned $($Window.Left),$($Window.Top) " +
                   "$($Window.Width)x$($Window.Height), now reads $($rect.Left),$($rect.Top) ${width}x${height}. " +
                   "Pin it again before capturing."
        throw $message
    }

    Add-Type -AssemblyName System.Drawing
    $fullPath = [System.IO.Path]::GetFullPath($Path)
    $directory = [System.IO.Path]::GetDirectoryName($fullPath)
    if ($directory) { New-Item -ItemType Directory -Force -Path $directory | Out-Null }

    # Dot-sourcing made this process DPI-aware, so CopyFromScreen and the rect share one physical-pixel
    # space and the image is 1:1 with the coordinates a click takes.
    $bitmap = New-Object System.Drawing.Bitmap $Window.Width, $Window.Height
    try {
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        try {
            $graphics.CopyFromScreen($Window.Left, $Window.Top, 0, 0, $bitmap.Size)
        } finally {
            $graphics.Dispose()
        }
        $bitmap.Save($fullPath, [System.Drawing.Imaging.ImageFormat]::Png)
    } finally {
        $bitmap.Dispose()
    }

    return $fullPath
}
