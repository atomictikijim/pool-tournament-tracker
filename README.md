# PoolTournamentManager

A Windows desktop application for running pool tournaments at a bar, club, or league
night — from building a player/team roster through running the event and displaying
live results on a second screen.

## Install

Run Windows 10 or 11 on a 64-bit computer. Install with winget:

```powershell
winget install Atomictikijim.PoolTournamentManager
```

Or download `PoolTournamentManager-Setup-v<version>.exe` from the
[latest release](https://github.com/atomictikijim/pool-tournament-tracker/releases/latest).
To check the download, see [Checking a release download](#checking-a-release-download).

## Screenshots

These show the app at a finished eight-player single-elimination tournament. The main window
has the bracket and the prize payouts; the Display window shows the same event on a second
screen.

![Pool Tournament Manager main window](images/screenshots/main.png)

![Pool Tournament Manager Display window](images/screenshots/display.png)

## What it does

- **Player and Team rosters.** Keep a persistent roster of players (name, contact
  info, Fargo/TAP/APA 8-ball/APA 9-ball ratings) or teams (name, division, and the
  pool hall they play out of), reused across tournaments. Add and edit records in a
  focused pop-up editor, and delete one or many at a time (with a confirmation
  prompt; anyone still entered in a tournament is protected from deletion).
  Each player also carries a **season history** on the Players tab: events
  entered and played in, win/loss record, place in the season standings, and a
  head-to-head line against every opponent, read from every event including
  archived ones. Two rows for one person can be joined with **Merge…**: every
  tournament entry moves to the row you keep, its blank ratings are filled from the
  other row, and the other row is removed. Results, scores and tables are not touched.
  An event that already holds both rows keeps both, and the status line names it.
- **Six tournament formats**, selectable per event:
  - **Single Elimination** — standard seeded knockout bracket, with byes for
    non-power-of-2 entrant counts.
  - **Double Elimination** — winners/losers brackets with a grand final and
    bracket-reset rematch if the losers'-bracket champion wins it. The bracket runs at
    the largest power of two that fits, and any extra (lowest-seeded) entrants wait on
    a waitlist until the field grows to the next power of two.
  - **Modified Single Elimination** — APA's qualifier format: every entrant is
    guaranteed at least two matches before elimination is possible. The field splits
    into independent brackets of 6-8 (as evenly as possible, byes fill short brackets),
    and **each bracket crowns its own winner** — so a field of 24 produces three
    winners. Brackets never cross; entrants stay in the bracket they were drawn into.
    Match numbers run across the whole field as one bracket: 1-13 for a single
    grouping (exactly the APA sheet) and continuing (14-26 for sixteen entrants) when
    the field has more than one, so the board can be scored straight off it. Each box
    also names where its loser plays next ("Loser to 10").
    Winners are listed as "Qualified" (it's a qualifier for higher-level play, so there
    is no prize pool). Needs a count that divides into brackets of 6-8 (6-8, 12-16,
    18-24, 25-32, ...).
  - **Round Robin** — every entrant plays every other entrant once; standings ranked
    by wins, then head-to-head, then point differential, then games-won %.
  - **Ring Game** — a rotation-order money game, played under 9-ball or 10-ball rules
    (chosen per event): players buy in, shoot in a fixed order, and are paid the 5-ball
    and 9/10-ball payouts as they pocket them. Players cash out individually, and the
    session ends when only one player is left or as soon as the buy-in pot has been
    fully paid out.
  - **Chip Tournament** — a buy-in "lives" tournament: every player starts with a
    chip count, loses a chip on a loss, and is eliminated at zero; last player
    standing wins, with configurable 1st/2nd/3rd payouts. Starting chips can be a
    flat amount for everyone or assigned by skill range (e.g. Fargo 650+ get 3
    chips, under 450 get 6), and the tournament director can add or remove a
    player's chips on the fly during play (a penalty, or a bought chip). Players are
    shuffled and seated at tables in rotation (winner stays, next player up takes the
    loser's seat), with a live table board, Next Up queue, and per-player win-rate
    tracking.
- **Teams as entrants.** Single, Double, and Modified Single Elimination can be run
  with Teams instead of individual Players.
- **Official round times and sudden death (APA team tournaments).** Modified Single
  Elimination can be scheduled the way the APA runs a team tournament: each printed
  round gets one official start time (never one per match), and the normal time limit
  for a round gives that round's **sudden-death time** - the moment the APA's
  sudden-death rules apply to any of its matches still on a table. The APA's own
  limits are prefilled for the game (8-Ball 3 h 45 m, 9-Ball 3 h), the director can
  publish a different one, and the schedule shows on the Display window too. Both the
  Tournament tab (just above the bracket) and the Display window call the round being
  played live, work it out from the matches, and count down to its sudden-death time
  (reading "Waiting for start" until the published start arrives), show a ten-minute
  warning banner before the deadline, and turn red at zero; past the deadline both flag
  every match in that round still unfinished, so the director and the room see the same
  tables under sudden death. A round's start can also be published or corrected from the
  Tournament tab's live-round panel while the tournament is running, without going back to
  the settings form.
- **Entry fees and prize payouts.** Every format except Ring Game and Modified Single
  Elimination (a no-prize qualifier) can charge a per-entrant entry fee, take a
  percentage host cut, and split the remaining prize pool across any number of
  finishing places by percentage - shown live on the Tournament tab and Display window
  as entrants are decided. The Tournament tab's **Entries & entry fees** roster records which
  entrants have actually paid, and the payout summary shows collected against budgeted, so an
  unpaid or comped entry reads as money still to come rather than silently shrinking the prizes.
  **Money...** on the Tournament tab changes the fee, the host's cut and the paid places at any
  status - including after the event has finished - by writing those values alone, so the bracket and
  every result stay where they are. A **Paid** tick on each place records that its prize has been
  handed over (saved at once), and the window's warning then names those places and the money already
  paid; a finished event with nothing recorded is warned about too, as are entry fees already taken.
  Taking a tick back keeps the record - the amount, the day and time it was paid and when the tick
  was cleared - so a mis-click cannot erase a hand-out, and the warning names it as taken back. A tick is
  saved at once, so the window's Cancel button reads **Close** after the first one, and a line under
  the list says the ticks are kept and only the fee and the places wait for the save. When a fee
  change makes a place worth more or less than the amount on record, the row shows both figures
  ("recorded $24, now $30"), so the shortfall is visible at a glance. A **Still to pay** line under the
  list adds up the prizes of every place not ticked and the entry fees still short, so the pay table has
  its number at the end of the night. The Prize
  Payouts panel and the Display window mark a settled row with "(paid)". The window is usable from
  the keyboard - Alt+E, Alt+O, Alt+P and Alt+S reach the fee, the host cut, the places and Save
  money, and Esc closes - and each Paid tick carries a screen-reader name with its place, person and
  amount.
- **Export and print.** **Export...** on the Tournament tab writes the final results, the payouts,
  the standings, the round table sheet and the per-table history out as one printable HTML page
  (open it and Ctrl+P) or as one CSV per section for a spreadsheet. The payouts sheet gives each
  funded place, what it pays, what was recorded as paid and the day and time it was recorded, so the
  pay table can print it and keep it. Table history gives each
  table's matches run, average match length and reopened (disputed) results, read from the
  table every finished match keeps. Each tournament can carry a real **event date**,
  which the exports print instead of the day it was set up; a tournament without one exports the
  creation date and says so. The date can be set or corrected from the Tournament tab at any time -
  including while the event is running or after it has finished - without rebuilding the bracket.
- **Pace projection.** Once a match has been played, the Display window's **PACE** line projects the
  finish from this event's own average match length (how many matches are left, across how many
  tables), and for a round with a published start says how far past its sudden-death time the round
  is projecting - in red when it is running late.
- **Live match operation.** Assign tables (saved on pick, and releasable with **Clear** before
  the match starts), start/finish matches with a live elapsed timer, and report scores — the
  bracket, standings, or ledger update immediately. Start and Reopen enforce the same
  one-unfinished-match-per-table rule the picker lists, and a match that is already running can
  be moved to another table from its own box.
- **Withdrawals and forfeits.** When an entrant leaves - a no-show or a walkout - **Withdraw** on the
  Tournament tab's entry roster records every match they had left as a forfeit to their opponent,
  with no invented score: the bracket advances, the standings stay true, and the box says "Forfeit -
  no score". Double Elimination's later losers-bracket walkover is settled as it appears, and
  **Reinstate** undoes a mistaken withdrawal.
- **Round table sheet.** The live round as one working list above the board: every unfinished match
  in match order with its table picker and **Start**, and a strip of every table marked free, picked
  or live - so a whole round can be assigned and started from one place, and the sheet moves on to the
  next round by itself. **Assign tables** gives every match still to start a free table in one action
  (in match order, saved once), keeping any pick already made and telling you how many matches are
  still waiting when the tables run out.
- **One copy at a time.** Starting the app while it is already running brings the existing
  window forward and closes the new copy before it touches the database, so two windows can
  never write the same `tournaments.db`.
- **Unfinished-only view.** A toolbar toggle (on the Tournament tab and the Display
  window) strips every finished match off the bracket, leaving the matches on tables
  and still to come, with the rounds that have played out closed up behind them -
  columns and rows both - so the board shrinks to what is left.
- **Winners / losers bracket views.** The same toolbar's **View** picker reads a
  double-elimination bracket one band at a time - the winners side or the losers side
  on its own, slid into the corner with the canvas trimmed to it.
- **Correct a finished match.** Every completed match box has a **Reopen** button: fix
  the score and click Finish again, and the bracket re-advances from the corrected
  winner. Any later match that depended on the old result is cleared and re-created as
  **Scheduled** so it can't stand on a result that changed, and Round Robin standings,
  Final Results and prize payouts all recompute. A score that can't be a result (a tie or a
  negative) is refused before it is recorded, and one far above the game's normal range is
  confirmed first, so a stray digit can't quietly decide a match.
- **Not Started tournaments can be reshuffled or edited.** A bracket/Round Robin
  tournament sits at Not Started until its first match starts - until then, its
  bracket can be reshuffled (a fresh 100% random draw) or its settings edited and
  saved in place, both from the Tournament tab. Once a match starts, both lock in.
- **A data check for old leftovers.** Backups → Check data scans every tournament for
  a table picked for two unfinished matches, a match finished before its feeder, and
  a status that disagrees with the matches. It lists each problem with the obvious
  repair: release the extra table picks, reopen the impossible result, or move a
  status forward to match its matches. A status that is ahead of its matches is never
  moved back. Locked tournaments are left alone, and nothing else is changed. A repair
  saves its own backup of the database first and shows the file, so a repair that looks
  wrong can be undone with Restore selected… without losing the play since the app started.
  The twelve-copy clean-up leaves that copy alone until the app closes.
- **A quiet update check.** At startup the app asks GitHub for the project's latest
  published release and compares it with its own version. If a newer one exists, a
  button in the header says "Update vX available" and opens the release page with
  the installer and notes. With no release yet or no connection, nothing is shown
  and nothing is reported.
- **Lock a finished tournament.** A Completed event can be locked from the Tournament
  tab (with a confirmation): from then on no result, date, table, entry fee or round
  start can change until it is explicitly unlocked. The board's Reopen button, the
  Paid boxes and the date controls follow the lock, and the list shows
  "Completed · Locked".
- **Archive a tournament instead of deleting it.** Archive on the Tournament tab
  (with a confirmation) takes a tournament out of the working list — and off the
  board — while keeping it and every result exactly as it was. Archived events are
  found again under the **Archived** status filter, where **Restore** puts them back
  in the list unchanged, so a mis-click never costs a tournament its history.
- **Delete a tournament** you no longer need from the Tournament tab (with a
  confirmation prompt); its bracket/matches/tables are removed while the players and
  teams stay on their rosters. The tournament list can also be filtered by status
  (All / Not Started / In Progress / Completed / Archived).
- **Duplicate a tournament as next week's setup.** **Duplicate** copies the format,
  tables, entry fee, host cut, payout places, sudden-death limit and the full roster,
  and draws a fresh bracket or schedule - with no matches, scores, results, entry money
  or published round starts. The copy is named "... (copy)", starts Not Started and
  opens ready to adjust or rename.
- **Final results and payouts.** When a tournament completes, a Final Results column
  lists every entrant in finishing order with any prize their place earned — shown on
  the Tournament tab and the Display window, and working even when no prizes are set.
- **Second-screen Display window.** A read-only, projector-friendly window mirroring
  the live bracket/standings/rotation board and final results, for the room to watch —
  with a one-key (F11) full-screen mode for projecting. Its "Now Playing" board pairs each
  table with the match's number, so matches can be called by number and table. The bracket
  draws winners progression solid and every loser's path dashed, so both flows stay readable
  once a big board is fitted to the screen, and clicking a match traces its path - the matches
  that fed it, its winner's route and its loser's drop - while the rest of the board dims. A
  **Next Up** strip under the board lists the matches ready to start in play order (the printed
  match number on a Modified board), each with its round and picked table, so the room can be told
  who's next without reading the bracket.
- **Automatic backups and restore.** A timestamped copy of the database is saved before
  every startup and every ten minutes while the app is open (plus one on exit; the last
  twelve are kept). The first start on a new version marks its copy with that version
  (`...-before-0.97.db`) and keeps it outside that twelve-copy rotation, so the data from
  before the upgrade stays restorable after a full night of play. A **Backups** button in
  the header takes an extra copy on demand,
  restores an earlier one (the replaced data is kept as a safety copy), or opens the
  folder. **Test this copy** opens the chosen file and counts its rows, so a copy that cannot be
  read is found now, not when it is needed. **Save a copy elsewhere…** writes the chosen copy to
  another folder or memory stick and checks it, because a copy on the same disk does not survive a
  disk failure. Everything stays under `%LOCALAPPDATA%`, never beside the exe.
- **A restart note.** The app keeps a small marker file while it runs and removes it on a normal
  exit. If the last run was cut short - a crash, a power cut, a forced restart - the next start
  shows a note above the tabs: when that run started, every match the record still shows as
  playing (with its score and table), a ring game's rack and shooter, and what to check. It
  changes nothing by itself; **Close** hides it.
- **Built-in contextual help.** Every tab has a **?** button that opens a pop-up guide
  for that tab, so the instructions are available right inside the app.
- **About box.** An **About** button in the header (on every screen) shows the app
  version, description, copyright/license, and a link to the project.
- **Nine colour schemes**, chosen from the header's **Appearance** picker and applied to the
  whole app instantly: Light, Dark, Slate, plus league-inspired palettes (APA League, USA Pool
  League, BCA Classic, Nineball Tour, TAP League). The default **Match Windows** follows your
  Windows light/dark setting live, and your choice is remembered between runs.

See [FUNCTIONS.md](FUNCTIONS.md) for a full walkthrough of every screen and feature.

## Project layout

- `PoolTournamentManager.sln` — solution file
- `src/PoolTournamentManager.Core` — domain entities, enums, and pure business logic
  (bracket generation, seeding, round-robin scheduling/standings, ring game, chip
  tournament) — no UI or database dependencies, fully unit-testable
- `src/PoolTournamentManager.Data` — EF Core + SQLite persistence and migrations
- `src/PoolTournamentManager.App` — the WPF desktop application (MVVM via
  CommunityToolkit.Mvvm)
- `tests/` — one test project per `src/` project

## Running it

Requires the .NET 8 SDK.

```powershell
dotnet build PoolTournamentManager.sln
dotnet run --project src/PoolTournamentManager.App
```

Tournament data is stored in a local SQLite database under
`%LOCALAPPDATA%\PoolTournamentManager\tournaments.db`, created and migrated
automatically on first launch — no setup required.

## Building an installer

To hand the app to someone else (or install it on another Windows computer) as a
proper `Setup.exe` — Start Menu shortcut, uninstaller, no .NET runtime required on
the target machine — run:

```powershell
./build-installer.ps1
```

This publishes a self-contained `win-x64` build and compiles it into
`installer/output/PoolTournamentManager-Setup-v<version>.exe` via [Inno
Setup](https://jrsoftware.org/isinfo.php) (`installer/PoolTournamentManager.iss`).
Install Inno Setup once first if it isn't already on this machine:

```powershell
winget install --id JRSoftware.InnoSetup -e
```

Uninstalling the app removes the installed program files only — it never touches
`%LOCALAPPDATA%\PoolTournamentManager`, so a reinstall picks up existing tournament
data untouched.

## Checking a release download

Each release attaches the setup file, `SHA256SUMS.txt` and a GitHub build
provenance attestation. To check a setup you downloaded, run these in the
download folder with the real file name in place of the example:

```powershell
# Compare the hash with the line for this file in SHA256SUMS.txt on the release page.
(Get-FileHash .\PoolTournamentManager-Setup-v0.96.exe -Algorithm SHA256).Hash.ToLower()

# Check that GitHub recorded this repository's release workflow as the build.
# (Needs the GitHub command line tool: winget install --id GitHub.cli)
gh attestation verify .\PoolTournamentManager-Setup-v0.96.exe --repo atomictikijim/pool-tournament-tracker
```

## Signing the installer

A setup file with no signature makes Windows SmartScreen warn on every download. The
build signs the setup when it is given a certificate:

```powershell
$env:PTM_SIGN_PFX = "C:\keys\pool-tournament.pfx"
$env:PTM_SIGN_PFX_PASSWORD = "..."   # read from a password manager; never write it into a file
./build-installer.ps1 -Sign
```

A certificate that is already in the Windows store (a hardware token or a cloud key
store) works too: set `PTM_SIGN_THUMBPRINT` instead, and `PTM_SIGN_STORE=LocalMachine`
if that is where it lives. `PTM_SIGN_TIMESTAMP_URL` changes the timestamp server.

The build signs the app exe before Inno Setup packs it and the setup after compiling
it, then checks both signatures with `signtool verify`. When `-Sign` is given and no
certificate is set, the build stops before it publishes anything.

### Add the signing secrets to the repository

The release workflow signs by itself when the repository holds two secrets. Make them
once, in this order. The two names must match exactly, or the build will not find them.

1. Open a PowerShell window on the machine that holds the `.pfx` file.
2. Run this command to turn the `.pfx` file into base64 text. Change the path to your
   file:

   ```powershell
   [Convert]::ToBase64String([IO.File]::ReadAllBytes("C:\keys\pool-tournament.pfx")) |
       Set-Clipboard
   ```

   `Set-Clipboard` puts the long text on the clipboard. To keep it in a file instead,
   use `Set-Content .\pfx-base64.txt -NoNewline`.
3. Open the repository page on GitHub, then select **Settings** > **Secrets and
   variables** > **Actions**.
4. Select **New repository secret**. Put the name `PTM_SIGN_PFX_BASE64` in the name
   box, paste the base64 text in the secret box, then select **Add secret**.
5. Select **New repository secret** again and add the password beside it: name
   `PTM_SIGN_PFX_PASSWORD`, value = the password of the `.pfx` file.
6. Delete the `.pfx` file and the base64 text when you are done. `.gitignore` stops
   `*.pfx` and `*.p12` files from going into the repository.

The next release tag then signs the app exe and the setup. Without the secrets the
release still publishes, and its log says the setup is unsigned.

How to get a certificate, in order of cost:

- **SignPath Foundation** — free for open-source projects under an OSI licence (this
  one is GPL-3.0). They check that the file was built from this repository and sign it
  with their certificate, whose key is held in their hardware security module. They sign in
  their own service, not with a key you hold, so this route replaces the two secrets below
  with SignPath's own GitHub Action. Apply at [signpath.org](https://signpath.org/).
- **Azure Artifact Signing** (formerly Trusted Signing) — about US$10 a month, on a paid
  Azure subscription. Public certificates for individual developers are limited to the
  USA and Canada.
- **A code-signing certificate from a certificate authority** — about US$300–500 a
  year, and it needs a hardware token or a cloud key store.

Signing does not remove the warning on the first download: SmartScreen builds
reputation from clean installs over some weeks. It does show the publisher's name, and
the warning stops once the file has enough download history.

`installer/Sign-Build.ps1` does the work; run it with `-Check` to see whether this
machine is set up to sign.

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io/), certificate by
[SignPath Foundation](https://signpath.org/).

| Role | Who | What it means |
| --- | --- | --- |
| Authors | [atomictikijim](https://github.com/atomictikijim) | May change the source code without another review. |
| Reviewers | [atomictikijim](https://github.com/atomictikijim) | Must review each change from a person who cannot commit. |
| Approvers | [atomictikijim](https://github.com/atomictikijim) | Decides if a release can be signed. |

See [PRIVACY.md](PRIVACY.md) for the full privacy policy. In short: the app sends one
request to GitHub at startup, to
`https://api.github.com/repos/atomictikijim/pool-tournament-tracker/releases/latest`,
to see whether a newer version is published. That request holds no personal data and
no tournament data, and the app sends nothing else unless the user asks for it.
Tournament data stays on this computer, in `%LOCALAPPDATA%\PoolTournamentManager`.

## Tests

```powershell
dotnet test PoolTournamentManager.sln
```

Core tournament logic (bracket generation for all three elimination formats,
seeding, round-robin scheduling/standings, ring game, chip tournament) is covered by
fast, UI-free unit tests in `tests/PoolTournamentManager.Core.Tests`.

The money window also has a UI test in `tests/PoolTournamentManager.App.Tests`. It
opens the real window off screen on its own STA thread, reads the access keys and
screen-reader names, ticks a place and types a fee, so a binding that undoes a tick
fails the build.

CI also builds the installer, installs it silently on the Windows runner, checks
the installed exe, Start Menu shortcut and uninstall entry, starts the app once,
and uninstalls it again (`installer/Test-Setup.ps1`).

## License

Copyright © 2026 James Milne.

PoolTournamentManager is free software: you can redistribute it and/or modify it
under the terms of the **GNU General Public License** as published by the Free
Software Foundation, either **version 3** of the License, or (at your option) any
later version. It is distributed in the hope that it will be useful, but WITHOUT ANY
WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A
PARTICULAR PURPOSE. See the [LICENSE](LICENSE) file for the full text, or
<https://www.gnu.org/licenses/>.

In short: you may use, modify, and sell it, provided you keep the original copyright
and attribution notices intact and release any modified/derivative versions under the
same GPL-3.0 (or later) terms.

## More documentation

- [FUNCTIONS.md](FUNCTIONS.md) — end-user instruction manual for every screen and
  feature.
- [PROGRESS.md](PROGRESS.md) — development change log, version by version.
- [NOTES.md](NOTES.md) — technical gotchas and lessons learned during development.
- [CLAUDE.md](CLAUDE.md) — project conventions and versioning/commit policy.
