---
name: run-app
description: Build, launch, and drive the PoolTournamentManager WPF desktop app to verify a change works end-to-end. Use whenever asked to run/start/screenshot the app, or to confirm a change works in the real UI (not just tests). Encodes this app's build commands, the LOCALAPPDATA database location, and the UI-automation traps documented in NOTES.md.
---

# Running PoolTournamentManager

WPF desktop app, `net8.0-windows`, WinExe. MVVM (CommunityToolkit.Mvvm), DI wired in
[App.xaml.cs](src/PoolTournamentManager.App/App.xaml.cs), SQLite via EF Core.

## Build and launch

From the solution root:

```powershell
dotnet build PoolTournamentManager.sln          # always build first; never run a broken build
dotnet run --project src/PoolTournamentManager.App
```

The exe also lands at `src/PoolTournamentManager.App/bin/Debug/net8.0-windows/PoolTournamentManager.App.exe`
if you need to launch it directly (e.g. background it and then drive it).

On startup `App.xaml.cs` calls `dbContext.Database.Migrate()`, so the live DB is
migrated to head automatically — you do NOT need to apply migrations by hand before running.

## Where the data lives

`%LOCALAPPDATA%\PoolTournamentManager\tournaments.db` (see
[PoolTournamentDbContextFactory.cs](src/PoolTournamentManager.Data/Persistence/PoolTournamentDbContextFactory.cs)).

- To inspect or copy the DB, you MUST copy the `-wal` and `-shm` sidecar files alongside
  `tournaments.db` — a plain copy of just the `.db` looks stale (recent committed writes
  live in the WAL). This exact mistake wasted time in a prior session (see NOTES.md).
- To test first-run behavior, move/rename the whole `PoolTournamentManager` folder aside;
  the app recreates it. Restore it afterward to keep the user's real data.
- Never delete the user's real dev DB to "reset" — copy it aside first.

## Driving the UI to verify (READ THIS before automating clicks)

### Pin the window first, with the script

Before any click or screenshot, dot-source
[scripts/Pin-AppWindow.ps1](scripts/Pin-AppWindow.ps1) and pin each window you need — do not
hand-roll the lookup:

```powershell
. "<repo>\.claude\skills\run-app\scripts\Pin-AppWindow.ps1"
$main    = Pin-AppWindow -Title 'Pool Tournament Manager' -Width 1200 -Height 700
# capture the pinned window at 1:1 and click the pixels you measured on it:
Save-AppWindowScreenshot $main 'screenshots\.tmp-check\main-before.png'
Invoke-AppClick $main 198 114        # Tournament tab
Invoke-AppClick $main 598 153        # "Open Display Window" button
# wait for the second screen instead of polling, then pin it the same way:
Wait-AppWindow 'Pool Tournament Manager - Display' -TimeoutSeconds 10 | Out-Null
$display = Pin-AppWindow -Title 'Pool Tournament Manager - Display' -X 1400 -Y 40
Save-AppWindowScreenshot $main 'screenshots\.tmp-check\main-after.png'   # one capture at the end of the batch
```

It encodes both traps this repo has lost clicks to (NOTES.md, the 2026-12-04 addendum under
"Driving the app with synthetic mouse clicks"). It matches an **exact title** with `EnumWindows`,
because `(Get-Process PoolTournamentManager.App).MainWindowHandle` returns the process's first
visible, unowned top-level window — the **Display**, once that is open. And it runs
`ShowWindow(SW_RESTORE)` before `SetWindowPos`, reads the rect back, and **throws if the pin did
not take**, since the pin is the origin every click is computed from.

It also calls `SetProcessDPIAware()` on load, which must happen before any GDI/cursor call in the
process — so dot-source it in *every* capture/click call, not only the first. A title miss names
the app's own windows and a count only, never the user's desktop; `Get-AppWindowTitle` is there
when you deliberately want the list. Once the rect has taken, the pin waits about a second before
returning, so a click straight after it is safe — no pause of your own needed.

Clicks go through `Invoke-AppClick <pinned window> <x> <y>`: pass the object the pin returned and the
pixel you measured on that window's screenshot, so the pin's rect is the origin. Dot-sourcing already
made the process DPI-aware, so the cursor lands in the screenshot's physical pixels. It **throws if the
point is outside that window**, which is what catches a screen coordinate passed by mistake, or a point
measured on the Display but clicked on the main window. Do not paste an `Add-Type`/`mouse_event` block
into a check — the script holds the only one. It also **refuses to press when the window under the
cursor belongs to another process** (restoring the cursor and saying which pid it found): if the app
lost the front since the pin, that click would land on the user's browser, so re-pin instead of
clicking. `Pin-AppWindow` asks for topmost without `SWP_NOZORDER` and verifies `WS_EX_TOPMOST` after
the move, throwing if the pin did not really take.

Screenshots go through `Save-AppWindowScreenshot <pinned window> <path>` for the same reason: it
writes the pin's rect at 1:1 (physical pixels, since the process is DPI-aware), creates the folder,
and throws if the window moved or resized since the pin instead of saving an image whose coordinates
no longer match the clicks.

To wait for a window that does not exist yet (the Display right after "Open Display Window"), call
`Wait-AppWindow 'Pool Tournament Manager - Display' -TimeoutSeconds 10` instead of writing a
`Get-AppWindowTitle` polling loop: it returns `Handle`/`Title`, or throws naming the app's open windows.

Prior sessions hit real, time-wasting traps here — all documented in NOTES.md:

1. **TabControl content is invisible to UI Automation.** After the custom `TabControl`
   template, `AutomationElement.FindAll` returns ZERO elements for anything inside the
   selected tab's page — buttons, text, all of it — even though it renders and is
   mouse/keyboard-interactable. The content is real (confirm via screenshot). Fall back to
   coordinate-based mouse clicks, not automation-element lookups, for anything on a tab page.

2. **"Report Result" first click after typing scores often no-ops.** A synthetic click
   immediately after typing both scores routinely does nothing on the FIRST click; a second
   click always works. Prefer a genuine slower pattern (pause between typing and clicking).
   If you see a no-op, retry the click once before concluding anything is broken. Do NOT
   spam-click: `[RelayCommand]`s here don't guard against concurrent execution, and a
   too-fast retry can race a second `SaveChangesAsync` on the non-thread-safe `DbContext`
   (this produced a scary-but-spurious FOREIGN KEY crash once — it was not a real defect).

3. **A click fired in the same breath as the pin used to be swallowed.** A live check pinned a
   freshly launched window and clicked immediately: the pin had taken exactly (`GetWindowRect` read
   `26,26 1200x700`), yet the app stayed on the Players tab, the Display window never opened, and the
   check needed a retry. `Pin-AppWindow` now waits about a second after the rect takes, so the
   batch's first click is safe; if you ever pin by hand, add that pause yourself. Either way, where a
   click is meant to change what is on screen, confirm the change instead of assuming it landed.

4. **Verify behavior, not just appearance.** For every version bump the change log records
   an end-to-end manual verification. Match that bar: actually create/play a tournament,
   report results, and confirm the observed state change — screenshots plus a described
   click sequence.

## Tests

```powershell
dotnet test PoolTournamentManager.sln
```

Core logic (bracket generation, seeding, round-robin scheduling/standings, validation) is
unit-tested in `tests/PoolTournamentManager.Core.Tests` with no UI. Add/extend those tests
for any algorithm change — they are the fast feedback loop; UI automation is the slow,
trap-laden one.
