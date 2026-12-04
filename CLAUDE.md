# PoolTournamentManager

A C# Windows desktop executable application for managing pool tournaments.

## Project Layout

- `PoolTournamentManager.sln` — solution file
- `src/PoolTournamentManager.Core` — entities, enums, repository interfaces, and the pure
  domain services (bracket generation, scheduling, ring game, chip game, prize payouts); no UI
- `src/PoolTournamentManager.Data` — EF Core `DbContext`, SQLite repositories, and migrations;
  the database file lives under `%LOCALAPPDATA%`, never next to the executable
- `src/PoolTournamentManager.App` — the WPF app: windows, view-models, services, themes,
  in-app help, and the second-screen Display window
- `tests/PoolTournamentManager.Core.Tests`, `tests/PoolTournamentManager.Data.Tests`,
  `tests/PoolTournamentManager.App.Tests` — xUnit suites for each project; the App suite
  targets `net8.0-windows` and only runs on Windows
- `README.md` and `FUNCTIONS.md` — user-facing overview and manual, kept in sync with behavior
- `PROGRESS.md` and `NOTES.md` — version history and engineering notes
- `installer/`, `build-installer.ps1`, `images/` — installer definition and packaging assets
- `.github/workflows/ci.yml` — Windows CI that restores, builds, and tests every push

This is the `atomictikijim/pool-tournament-tracker` repository (default branch `master`), so
the versioning and commit policy below applies to every change.

## C# / Windows Executable Best Practices

- Target an explicit TFM in every `.csproj` (e.g. `net8.0-windows`) — avoid floating/implicit TFMs.
- Separate UI from logic: keep WinForms/WPF code-behind thin; put business logic in
  services/view-models that can be unit tested without spinning up a UI.
- Enable nullable reference types (`<Nullable>enable</Nullable>`) on new projects.
- Install a global exception handler so the app fails with a logged error dialog instead
  of a silent crash or raw stack trace. This is WPF, so that means
  `Application.DispatcherUnhandledException` (with `e.Handled = true`) plus
  `AppDomain.CurrentDomain.UnhandledException` as the last-resort net, as `App.xaml.cs`
  does; `Application.ThreadException` is a WinForms hook this app doesn't use.
- Store tournament/user data under `%APPDATA%` or `%LOCALAPPDATA%` (or a local
  SQLite/LiteDB file there) — never write app data next to the executable, since
  `Program Files` installs are typically read-only for standard users.
- Build and run `dotnet build` (and `dotnet test`) from the solution root before every
  commit — never commit a change that doesn't build or breaks a test.
- Prefer `dotnet publish -p:PublishSingleFile=true -p:SelfContained=true` for
  distributable builds so end users don't need to separately install a matching
  .NET runtime.
- Keep secrets/connection strings out of source; use user secrets or a local
  untracked config file for anything environment-specific.

## Windows & modal dialogs (theming consistency)

Every WPF `Window` in the app — the main window, every modal dialog (the player/team
editors, Help, About, and any future dialog), and the second-screen Display window — MUST be
themed identically so it tracks the live Windows light/dark setting the same way the main
window does. A new window that skips any part of this looks correct in light mode but shows a
white body and/or a light native title bar in dark mode. When adding a window, follow this
exact pattern (copy from `PlayerEditorWindow`, `HelpWindow`, or `AboutWindow`):

- **Root `<Window>`:** set `Background="{DynamicResource AppBackgroundBrush}"` and
  `Icon="Assets/Logo.png"`. Never hard-code a color — use the `DynamicResource` palette brushes
  (`TextPrimaryBrush`, `TextSecondaryBrush`, `CardBackgroundBrush`, `SurfaceBackgroundBrush`,
  `AppBorderBrush`, `AccentPrimaryBrush`, …) for every surface, text, and border, exactly as the
  main window does. The implicit `Window`/`TextBlock` styles in `Themes/Generic.xaml` supply the
  default foreground; keeping everything `DynamicResource` is what lets a live theme switch
  repaint the window with no restart.
- **Constructor:** take `ThemeService` as a parameter and colorize the native title bar once the
  HWND exists:

  ```csharp
  public MyDialog(MyViewModel viewModel, ThemeService themeService)
  {
      InitializeComponent();
      DataContext = viewModel;
      SourceInitialized += (_, _) => themeService.ApplyTitleBar(this);
  }
  ```

  The `SourceInitialized` hook is REQUIRED — WPF resources can't reach the native title bar, so a
  window created after startup won't match dark mode without this call (see
  `Services/ThemeService.ApplyTitleBar` and `Services/TitleBarColorizer`).
- **Launching:** open it with `new MyDialog(viewModel, _themeService) { Owner = this }` from
  code-behind that already holds the `ThemeService` (as the editor/Help/About handlers do), or
  resolve it from DI. Always set `Owner` so it centers on and stays above the main window.
- **Read-only bindings:** a get-only source property bound into `Run.Text` (or any other
  two-way-by-default target, e.g. a `Hyperlink.NavigateUri`) needs an explicit `Mode=OneWay`, or
  WPF throws "a TwoWay or OneWayToSource binding cannot work on the read-only property" at
  runtime (see NOTES.md).

For anything beyond straightforward brush usage — restyling a control, editing a palette brush
key, or touching a `DataTrigger`/`Style` that sets `Foreground`/`Background`/`Visibility` — read
the `wpf-theming` skill BEFORE editing anything under `Themes/`.

## Manual UI Testing (DPI awareness)

When verifying a change by driving the running WPF app with synthetic input (screenshots +
mouse clicks / keystrokes), you MUST account for display scaling or clicks will land in the
wrong place. A screenshot captured with `Graphics.CopyFromScreen` is in physical pixels while
`SetCursorPos` in a non-DPI-aware process uses logical pixels, so whenever the display scale
isn't 100% the two disagree by the scale factor and every click misses. Check rather than
assume: `(Get-ItemProperty 'HKCU:\Control Panel\Desktop\WindowMetrics' -Name
AppliedDPI).AppliedDPI` reads 96 at 100% (this machine currently reads 96).

Rules for any screenshot/click automation (PowerShell or otherwise):

- Call `SetProcessDPIAware()` **first**, before any GDI or cursor call, in *every* process/
  tool-call that captures or clicks — so capture and cursor share one physical-pixel space.
  Dot-sourcing `.claude/skills/run-app/scripts/Pin-AppWindow.ps1` does that (and its one
  `Add-Type`) at load, so use the script rather than declaring either yourself.
- Find the window by **title**, not by `MainWindowHandle`: `(Get-Process PoolTournamentManager
  .App).MainWindowHandle` returns the process's first visible, unowned top-level window, which is
  the **Display** window once it is open — so "pin the main window" then moves the second screen.
  Enumerate with `EnumWindows` + `GetWindowText` and match `"Pool Tournament Manager"` (main) or
  `"Pool Tournament Manager - Display"` exactly.
- Pin the window once: `ShowWindow(h, SW_RESTORE)` if it isn't already restored (without it
  `MoveWindow` can return yet change nothing), `MoveWindow` to a known origin/size, then
  `SetWindowPos` HWND_TOPMOST with `SWP_NOMOVE | SWP_NOSIZE`. **Read the rect back** with
  `GetWindowRect` and confirm it before reading any coordinates — the pin is the origin every click
  is computed from, and a silently ignored move puts all of them off by the un-moved position.
  Capture that exact rect at 1:1 and read click coordinates straight off that screenshot. Don't
  re-`ShowWindow`/restore between steps — the restore belongs to the one-time pin; between steps it
  moves the target.
- **Let the pin do the waiting.** A synthetic click fired in the same breath as the pin used to be
  swallowed: the rect was correct but the window wasn't ready to route the click, so the app stayed
  on the old tab and the click landed on the wrong control. `Pin-AppWindow` now waits about a second
  after the rect takes and before it returns, so a batch can click straight after it — only a
  hand-rolled pin needs a pause of its own. Where a click is meant to change what is on screen,
  confirm the change instead of assuming it landed — `Wait-AppWindow 'Pool Tournament Manager -
  Display' -TimeoutSeconds 10` turns "the Display should open" into a check rather than a polling
  loop of your own.
- Send clicks through `Invoke-AppClick <pinned window> <x> <y>` from that same script: pass the
  object `Pin-AppWindow` returned plus the pixel you measured on that window's 1:1 screenshot. It
  moves the cursor to `Left + x, Top + y` and clicks, and it **throws if the point falls outside
  that window**, which is what catches a screen coordinate passed by mistake or a point measured on
  the other window. It also **refuses to press when the window under the cursor belongs to another
  process** (restoring the cursor), so a lost foreground cannot turn into a click on the user's
  browser; re-pin instead. Don't paste an `Add-Type`/`mouse_event` block into a check — the script
  holds the only one.
- Capture through `Save-AppWindowScreenshot <pinned window> <path>`: it writes the pin's rect at
  1:1 in physical pixels, creates the folder, and throws if the window moved or resized since the
  pin — so a pixel read off the image is the window-relative point `Invoke-AppClick` takes. Don't
  add your own `System.Drawing` `Add-Type`/`CopyFromScreen` block.
- Keep the window topmost across the click (don't drop to HWND_NOTOPMOST between capture and
  click, or another window steals the foreground). `Pin-AppWindow` now asks for topmost without
  `SWP_NOZORDER` and verifies `WS_EX_TOPMOST` after the move, since a pin that only looks applied
  leaves the click unprotected.
- For a native modal (e.g. a `MessageBox`) that isn't the pinned window, capture the full
  virtual screen and scale the displayed-image coordinates by the physical/displayed ratio.
- The `TabControl` tab-page content is invisible to UI Automation, so coordinate clicks are the
  only option for anything on a tab — which is exactly why the DPI handling above matters.

See NOTES.md ("Driving the app with synthetic mouse clicks") for the full worked example, and
the `run-app` skill for the other UI-automation traps.

### Batch steps into as few tool calls as possible

Every separate PowerShell tool call is a point where the user's focus can get pulled away from
whatever they were doing, and on a stricter permission mode each call can require the user to stop
and approve it. A UI test that fires off ten single-click tool calls in a row (click, screenshot,
click, screenshot, ...) asks for that interruption ten times for one logical test. Treat that as a
cost to minimize, not a free action:

- **Combine every step you can predict in advance into one PowerShell invocation.** A full
  sequence — pin the window, click a tab, click a tournament row, open a dropdown, click an item,
  click Start, type a score, click Finish — is one script with `Start-Sleep` pauses between steps,
  not one tool call per click. Only split into a new tool call when a later step's coordinates or
  choice genuinely depend on inspecting a screenshot first (i.e. real conditional branching you
  can't predict), not out of habit.
- **Take one screenshot at the end of a batch**, not after every intermediate click, unless you
  actually need to *see* an intermediate state to decide the next action (e.g. confirming a
  dropdown opened before you can know where its items landed).
- **Dot-source `Pin-AppWindow.ps1` once per tool call and share its pin/click/screenshot
  helpers** across that whole batch, instead of separate tool calls each pasting their own
  `Add-Type`, `mouse_event` or `CopyFromScreen` block.
- Only fall back to one-action-per-tool-call when a step is genuinely unpredictable ahead of time
  (a modal whose exact layout you haven't seen yet, a value you must read off screen before
  deciding where to click next) — otherwise, script the whole test end-to-end and let it run.

## User-Facing Documentation

`README.md` (project overview) and `FUNCTIONS.md` (end-user instruction manual)
live at the solution root and must be kept in sync with the app's actual
functionality:

- Whenever a change adds, removes, or alters user-visible functionality (a new
  tournament format, a new tab/control, a changed workflow, etc.), update the
  relevant section(s) of `README.md` and `FUNCTIONS.md` in the same commit as the
  change.
- These updates are covered by the same auto-commit-and-push authorization as
  `PROGRESS.md`/`NOTES.md` below — no need to ask before committing/pushing doc
  updates bundled with a version-bump commit.

## Versioning & Commit Policy

Version format while pre-1.0: **`0.<major>.<ui>`**

- **Major functionality updates** (new features, new workflows, significant logic
  changes) bump the middle number: `0.1` → `0.2` → `0.3` ... The first functional
  version is `0.1`.
- **UI-only updates** (layout, styling, cosmetic/no-behavior-change tweaks) bump the
  third number under the current major, starting at `0.1.1`: `0.1.1` → `0.1.2` ...
  When a new major functionality version ships, the UI counter resets (e.g. `0.2`,
  then its first UI tweak is `0.2.1`).
- Trivial fixes (typos, comments, formatting) that are neither new functionality nor
  a UI change do not get their own version bump — fold them into the next
  functionality or UI commit.

**Auto-commit-and-push authorization:** completing and verifying a major
functionality change or a UI-only change is pre-authorized to be committed,
tagged, AND pushed automatically — do not stop to ask for confirmation on these
version-bump commits specifically. After every successful update, commit and
push (including tags) as the final step; do not leave verified work unpushed.
This authorization covers the routine `git push` / `git push --tags` of
version-bump commits to the normal upstream branch only; it does NOT cover
force-pushes, history rewrites, or any other git operation.

Workflow for every version bump:

1. Build the solution (and run tests, once they exist) and confirm it's green.
2. Commit with a message in the form `v0.X[.Y]: <short description>`.
3. Tag the commit with the same version string (e.g. `git tag v0.2`).
4. Push the commit and the tag (`git push && git push --tags`).
