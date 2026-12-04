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
$display = Pin-AppWindow -Title 'Pool Tournament Manager - Display' -X 1400 -Y 40
# capture each window's exact rect at 1:1 and click at (screenshot x + Left, screenshot y + Top)
```

It contains both traps this repo has already lost clicks to, so the next check calls it instead
of re-deriving them (background: NOTES.md, the 2026-12-04 addendum under "Driving the app with
synthetic mouse clicks"):

- It finds the window with `EnumWindows` + `GetWindowText` on an **exact title**, because
  `(Get-Process PoolTournamentManager.App).MainWindowHandle` returns the process's first visible,
  unowned top-level window — the **Display** window, once it is open — so "pin the main window"
  otherwise moves the second screen instead.
- It runs `ShowWindow(SW_RESTORE)` before `SetWindowPos`, because `MoveWindow` can return while
  changing nothing, then reads `GetWindowRect` back and **throws if the pin did not take** — the
  pin is the origin every click is computed from, so a silent miss must fail loudly.

Loading the script also calls `SetProcessDPIAware()`, which is required before any GDI/cursor call
in that process — so dot-source it in *every* PowerShell call that captures or clicks, not only
the first. When a title does not match, the error names only the app's own open windows and a
count of the rest — never the full desktop, which is the user's private windows. Call
`Get-AppWindowTitle` yourself if you deliberately need the whole list.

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

3. **Verify behavior, not just appearance.** For every version bump the change log records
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
