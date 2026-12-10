# Notes

Running log of issues discovered during development and the fixes used.
Newest entries at the top.

## 2026-12-10 — signing the installer, ready for a certificate

**The gap:** every download of the setup showed "Windows protected your PC", because the file carried
no signature.

**What can be done without the certificate:** everything but the signature. The build, the release
workflow and the checks are in place; the certificate needs a person to obtain one.

**Three ways in, one script:** `installer/Sign-Build.ps1` takes the certificate from a .pfx file
(`PTM_SIGN_PFX` + `PTM_SIGN_PFX_PASSWORD`), from base64 of that file (`PTM_SIGN_PFX_BASE64`, which is
how a GitHub secret holds a binary file), or from a certificate in the store (`PTM_SIGN_THUMBPRINT`,
with `PTM_SIGN_STORE=LocalMachine` when it lives there). It runs signtool with SHA-256 and a
timestamp, then `signtool verify /pa` on the result: a signature that cannot be checked is not a
signed build.

**Sign before packing, and again after:** the app exe is signed in `publish/win-x64` before Inno Setup
packs it, so the copy under Program Files is signed too; the setup is signed after ISCC compiles it.
Signing the uninstaller would need Inno Setup's `SignTool` directive, which depends on the compiler's
own settings, so the uninstaller stays unsigned - and that is not the file SmartScreen checks on a
download.

**The quiet failure the guard stops:** `-Sign` with no certificate must not publish. `-Check` runs
before `dotnet publish` and stops with the variable names and the README section. A release with no
secrets is allowed to go unsigned on purpose: `-AllowUnsigned` prints "UNSIGNED" and the file name, so
the log of a release says what it shipped.

**Tests that bite:** `InstallerSigningTests` runs the real script three ways (no certificate,
`-AllowUnsigned`, `-Check`) and checks the exit code and the words. It also fails if a line that
writes to the log ever carries the password, and if the build script and the release workflow stop
signing the same two files.

**What is still needed:** a certificate. The free route for an open-source project is SignPath
Foundation (GPL-3.0 qualifies; they check the build comes from this repository). Azure Artifact
Signing is about $10 a month, and public certificates for individuals are limited to the USA and
Canada. A bought certificate is $300-500 a year and needs a hardware token or a cloud key store.

**Expectation:** a signature does not silence SmartScreen on day one - reputation builds from clean
downloads over some weeks. The signature gives the file a publisher name and lets the warning fade;
an unsigned file never gets there.

## 2026-12-10 — a test that opens the money window

**The gap:** the accessibility test read `TournamentMoneyWindow.xaml` as text, so it proved only that
the file still held the right words. It could not show that a key reaches a box, or that a tick stays
ticked. That was item 11.

**A host, not a mock:** `WpfTestHost` starts one thread whose apartment is set to STA, creates the one
`Application` WPF allows, adds the same palette, theme and converter resources `App.xaml` merges, and
runs a dispatcher. A test sends its body there with `Run`, so the window opens at its real size off
screen (`Left = -20000`).

**Why a framework reference, not `<UseWPF>`:** that switch swaps the implicit usings for WPF's own
set, which drops `System.IO` and broke about 200 lines of the existing path-heavy tests.
`FrameworkReference Microsoft.WindowsDesktop.App.WPF` gives the types and leaves the usings alone.

**The tick is clicked, not set:** `Toggle` uses `CheckBoxAutomationPeer` and `IToggleProvider`, so the
click takes the same path as a keyboard and travels through the binding. Writing `IsChecked` in the
test would skip exactly what the test is for. Changing the binding to `Mode=OneTime` makes two of the
tests fail, so the check has teeth.

**The keys come back as typed:** `AccessText.AccessKey` is a `char` and keeps the letter's case, so
"T_ournament" gives `'o'`. Alt ignores case, so the test upper-cases the letters first.

**What the open window showed:** all four keys are rendered, each caption's `Target` is its box, the
three fee boxes and the three percent boxes carry their names, and the first Paid tick reads
"Prize paid to Ann Lee for 1st place, $24". The markup test and its copied XAML are gone.

## 2026-12-09 — keys and names on the money window

**The gap:** the captions were `TextBlock`s, so no access key existed and a screen reader reached each
box with no name at all. The Paid tick carried a `ToolTip`, which is a hover hint - UI Automation does
not read it as the box's name.

**Labels for the keys:** WPF access keys come from `Label Content="_Entry fee"` plus `Target`, and the
implicit `Label` style in `Themes/Generic.xaml` already sets `Foreground` to `TextPrimaryBrush`, so dark
mode still reads. `Padding="0"` keeps the spacing of the `TextBlock` it replaced.

**A Target alone does not name the box:** the render harness read `AutomationProperties.GetName` off
the live window and the three fee boxes came back empty - `Label.Target` links the key and the focus,
not the accessible name. Each box now carries `AutomationProperties.Name` with its caption in words.
That is the duplicate this window accepts: two places to keep in step, guarded by a test, in return
for a name every reader reports.

**Names built from the row:** `PrizePaymentRowViewModel.PaidTickName` is
"Prize paid to Ann Lee for 1st place, $24". Every tick otherwise reads as an identical "check box",
which is useless in a list of three or more. The ticked state is left to the reader.

**Why the test reads the markup:** there is no UI test harness yet (that is item 11), so a test that
loads the window would need a new STA host. The markup is copied next to the tests the way the palettes
are, and the test fails if a key or a name is dropped.

**The Button style prints the underscore:** `Content="_Save money"` read literally, because the
implicit Button style in `Themes/Generic.xaml` draws its content through its own `TextBlock`
`ContentTemplate` - no `AccessText`, so no key and a stray `_` on screen. This button now sets its own
`ContentTemplate` with an `AccessText` (keeping the themed `Foreground` binding the style needs) and
`AutomationProperties.AccessKey="Alt+S"` for the reader. The shared Button style was left alone: that
is a theme change for every button in the app, and no other button uses a key yet.

**No key on Close:** the second button's label is bound (`Cancel`/`Close`), and putting `_` in the
bound text would leak into the label and its automation name. Esc already closes the window.

## 2026-12-09 — a payment says when, not just which day

**The gap:** `Paid on` printed a date, so three prizes handed over between eight and nine o'clock
looked like one event. The time was stored in `PrizePaidAtUtc` all along, so nothing new is saved.

**On screen:** the money window's note uses the local short date and time (`"g"`), so the director
reads "paid 12/9/2026 8:30 PM" in the same shape as the rest of the window. The status line after an
untick reuses the same property rather than formatting the time a second way.

**On the sheet:** `Paid at` keeps the page's invariant `FormatDate` and adds `HH:mm` from the same
local moment - "9 December 2026 20:30". 24-hour time is there because a spreadsheet column of
"8:30 PM" sorts as text, and because a sheet filed with the league's records must read the same on
a machine with another culture. The column was renamed from `Paid on` because it now holds more
than a day.

## 2026-12-09 — a copy that leaves the disk

**The gap:** every backup sat in `backups` beside the database, so a disk failure took the data and
all twelve copies with it. The window showed the folder, but the user had to copy a file by hand.

**How it works:** `DatabaseBackupService.CopyBackupTo` copies the chosen file into a folder the user
picks, then calls `TestBackup` on the new file. The check is the reason the copy is worth anything:
a write to a failing stick can succeed and still produce a file that will not open, and the row
counts prove the copy holds what the original did.

**Why the name is never reused:** `NextFreeCopyPath` adds `-2`, `-3` and so on. Overwriting the
stick's only copy of last week's evening to save a file name would be a poor trade.

**Why a failed check deletes the copy:** a corrupt file that sits in a folder named like a backup is
worse than no file, because the next person to look assumes it works. Only the file this call just
wrote is deleted, and only after it fails its own check.

**Where the folder comes from:** `Microsoft.Win32.OpenFolderDialog` in the window's code-behind; the
view model takes the chosen path, so `CopySelectedTo` stays testable without a dialog. The status
line also compares drive roots and warns when the folder is on the data's disk.

## 2026-12-09 — testing a backup before it is needed

**The gap:** the Backups window could restore a copy but never say whether the copy was readable. A
damaged file was found at the worst possible moment - after the data it was meant to replace was
already lost.

**How it works:** `DatabaseBackupService.TestBackup` opens the file read-only, runs the same
integrity check and "is this one of our backups" check that `Restore` uses, then counts rows in
`Tournaments`, `Players`, `Teams` and `Matches`. It never opens the live database, so the test
cannot change anything.

**Why a missing table counts as none:** `Teams` arrived after the first release, so an old copy
would fail a plain `SELECT COUNT(*) FROM Teams`. `CountRows` checks `sqlite_master` first and
reports 0 for a table the copy predates.

**Where it shows:** a **Test this copy** button beside **Restore selected…**, enabled only with a
selection, and the result in the window's status line. A failure is reported there too, not thrown:
finding out that a copy is bad is the point of the button.

## 2026-12-09 — telling the director the last run was cut short

**The gap:** the follow-up said "the app repairs data at startup but never tells the director what
happened". There is no automatic repair at startup - migrations run, a backup is taken, and that is
all - so the honest fix is a note that names what the record shows and points at **Check data…**,
not a claim that something was fixed.

**How a cut-short run is known:** `SessionMarker` writes `%LOCALAPPDATA%\PoolTournamentManager\
session.txt` with the run's start (ISO 8601, UTC) as the window loads, and `App.OnExit` deletes it.
A marker on disk at the next start is the only signal needed - no heartbeat, no write per action.
A forced kill, a power cut and a crash all leave it; a normal close never does. Every failure in
the marker is swallowed: a read-only folder must not stop the app from opening.

**Why the note is built from a snapshot:** `RestartNoteBuilder` is pure and takes the tournaments
plus the previous start and a UTC-to-local function, so the words are testable on any machine and
the note can only say what the rows hold. It reads `GetIntegritySnapshotAsync` (AsNoTracking) so
the board's tracked tournament is untouched.

**What it says:** the run's start in local time, one line per in-progress match (names, score,
table, round), a ring game's rack and shooter, a chip event's remaining players, or "still in
progress, with no match running". The check list only names the score comparison when a match was
running, adds the money ticks when any hand-out or fee is on record, and always names **Check
data…**. An idle run gets one line: nothing was in play, copies are under Backups.

**Where it shows:** a card above the tab strip in the main window, bound to `HasRestartNote`, with
**Close** (`DismissRestartNoteCommand`). Not a modal: a note that blocks the board at the start of
a busy evening would be worse than the silence it replaces.

## 2026-12-09 — a button called Cancel that cannot cancel

**The gap:** the Paid tick writes the record the moment it is pressed (v0.87), so the window's Cancel
button never took a tick back - but its label promised it would. The button does still cancel the
typed fee, the host cut and the places, which is why it was not simply renamed for good.

**What it reads now:** `HasSavedTick` is `Payments.Any(p => p.HasRecord)` - a place with a recorded
hand-out, taken back or not. It is true on opening a window over an earlier payment, because the
Cancel button then cannot cancel that either. `CloseButtonLabel` is Close while it is true and Cancel
while it is false, so the label describes what the press will really do.

**The line under the list:** `TicksSavedNote` says what Close keeps and what `Save money` still holds,
and is empty until there is a tick, so an untouched window keeps its short list. It is raised from
`RefreshPreview`, the same path a tick, an untick and `RefreshPayments` already use - no new events.

**No new state:** nothing is saved, and the field is derived, so a reopen reads the same answer from
the entrant rows.

## 2026-12-09 — the payouts sheet reads the payouts, not a second calculation

**Why a section, not a button:** the Export dialog already owns the file work, the print page and
the CSV naming, so a payout sheet there needs no new dialog and no second writer. The money window
stays about editing money.

**Columns:** `Place | Entrant | Prize ($) | Paid ($) | Paid on`. The prize is what the place pays
now and the paid figure is `Entrant.PrizePaid` - two amounts, so a fee change after a hand-out
shows on the sheet as it does on the row. Both hand-out cells stay empty while nothing was
recorded; a taken-back record keeps its amount and date and adds `(taken back)`, because the
record is the proof that money moved.

**One source:** `TournamentExportService.Payouts` calls `PrizePayoutService.ComputePayouts` -
the call the money window's list makes - and filters to rows that pay more than nothing, the same
rule that list uses. Nothing is recomputed, so the sheet cannot disagree with the screen.

**Dates:** `Paid on` reuses the page's `FormatDate` ("9 December 2026") in invariant English, not
the machine's short date, so a sheet filed with the league's records reads the same on any PC.

## 2026-12-09 — one line adds up the night's pay table

**The gap:** every hand-out was recorded and named, but nothing totalled what was left. The director
read the paid list and the roster header and added them up by hand.

**Derived, not stored:** `TournamentMoneyViewModel.StillToPayDisplay` is built from the list it sits
under - `Payments.Where(p => !p.IsPaid)` summed by place label, so a tied place is named once - plus
`UnpaidEntryFees`, each playing entrant's shortfall against the fee typed in the box. There is no
new saved field and no second source of truth.

**The typed fee, not the saved one:** `UnpaidEntryFees` uses the window's `EntryFee`, not
`tournament.EntryFee`, so the figure follows the box as the director types. `OutstandingEntryFees`
in `PrizePayoutService` reads the saved tournament and stays the roster's figure; the two agree
whenever the box has not been edited.

**Overpayments:** `Math.Max(0m, EntryFee - EntryFeePaid)` per entrant, the same rule
`OutstandingEntryFees` uses, so one entrant paying ahead never hides another's debt.

**Refresh:** `RefreshPreview` raises the six derived properties, which is the path a tick, an untick,
a fee change and `RefreshPayments` after a save all reach. A collected fee on the roster only shows
here after the window is rebuilt from the saved money.

## 2026-12-09 — the shortfall reads on the row, not only in the note

**The gap:** after v0.88 a place kept its recorded amount, and a fee change moved the amount it pays.
The row's right-hand figure showed the new amount and the note under it showed the old one, so the
director had to compare two lines to see that a place is now short. The payout was not wrong - the
record is the hand-out - but the difference was easy to miss.

**One derived line:** `PrizePaymentRowViewModel.RecordedAmountDisplay` is
`recorded $24, now $30` while `Entrant.PrizePaid` differs from the amount the place pays now, and
empty while they agree or nothing was recorded. It reads the same two values the note does, so there
is no second source of truth: `HasRecord` (any record, including one taken back) decides whether a
line can exist, and the amounts decide whether it does.

**Where it sits:** under the paid note in the row, gated through `NonEmptyToVisibilityConverter`, so
an agreed row keeps its one line and the list keeps its spacing. A taken-back record shows the line
too: the amount really was given, and a fee change still leaves it short.

**Rebuild, not events:** `Amount` is fixed per row, so the window re-reads the whole list after a
save (`RefreshPayments`) - exactly the path the v0.88 warning already used. A tick or untick raises
the property, because recording the current amount is what makes the two figures agree again.

## 2026-12-09 — taking a tick back keeps the record

**Why not just clear it:** the tick is the only proof that money changed hands. Clearing the amount
and the date on an untick made one mis-click destroy that proof, and the director had no way to see
that a hand-out had been recorded and then withdrawn. So an untick now writes
`TournamentEntrant.PrizePaidClearedAtUtc` and leaves `PrizePaid` and `PrizePaidAtUtc` alone.

**One source of truth for "paid":** `TournamentEntrant.IsPrizePaid` is `PrizePaid > 0` and no cleared
date. The money window's tick and the board's "(paid)" note both read it, so a taken-back record is
not shown as settled anywhere. A fresh tick clears the taken-back mark and writes the amount it pays
now, so the record always describes the last real hand-out.

**The note stays visible:** because `PaidDisplay` is non-empty for a taken-back record, the v0.87.1
collapse keeps the line under that row - which is the point: the row says what was paid and when the
tick was cleared. A row that was never ticked still has no line.

## 2026-12-09 — the paid note collapses when the place is not paid

**The symptom:** `PrizePaymentRowViewModel.PaidDisplay` is empty until the place is ticked, but the
`TextBlock` that shows it was always in the row, so each unticked place reserved one line of blank
space. The list looked unevenly spaced: gaps under the unticked places, and a real note only under
the ticked one.

**The fix:** the row's note now binds `Visibility` through `NonEmptyToVisibilityConverter` on
`PaidDisplay`, so it collapses while the place is unpaid and comes back the moment the tick writes
the payment. No view-model change was needed - `PaidDisplay` already goes empty on an untick and
raises `OnPropertyChanged`.

**How it was checked:** the off-screen render harness (see the entry of the same date) rendered the
window at its opening size, light ticked, light unticked and dark ticked. The unticked list is now
three even rows with no gaps; the ticked row keeps its note. Window height fell from 731 to 700 with
one place paid and from 728 to 681 with none.

## 2026-12-09 — a paid prize is recorded on the person, not the place

**Why the entrant:** `TournamentPrizePlace` rows are configuration and are replaced on every money
save, so a paid flag there would be deleted by the next edit. The place is derived from the finished
board (`PrizePayoutService`), so the payment belongs to the entrant who received it:
`TournamentEntrant.PrizePaid` and `PrizePaidAtUtc`. A corrected result then moves the place label but
never the fact that money changed hands.

**Immediate save, like the roster:** a tick writes the row's amount onto the entrant and saves through
the money window's `savePayment` callback (the repository, then `State.RefreshMoneySummary`), so a
recorded hand-out survives closing the window with Cancel. `PaymentSave` exposes the pending write so
a test can await it instead of racing it - the same shape `EntryFeeSave` uses.

**The warning has two sources, in this order:** recorded payments (named, with person and amount)
come first; "this event has finished, so its places may already have been paid out" stays as the
fallback for a finished event with nothing recorded. Entry fees already ticked are named on their own
line either way.

**When there is nothing to tick:** `ComputePayouts` returns rows only from a finishing order - an
elimination bracket has none until its final has been played - so the window says "No place pays a
prize yet" rather than showing a list that looks broken.

## 2026-12-09 — the money can change after the start; the board cannot

**Why a second window:** the settings form's save is a clear-and-rebuild (`ClearTournamentContent`
then `PopulateTournamentContent`) on purpose, so an edit redraws the bracket from the form. That is
exactly what a running event cannot have, so the money gets its own small path that writes three
values and nothing else. The event-date box already set this precedent.

**Places are replaced, not edited:** the number of paid places can go down, so every old
`TournamentPrizePlace` is tracked removed and the new set tracked added - the `TrackNew` /
`TrackRemoved` pair the form uses, because the parent is already tracked and EF cannot infer that a
child added to a navigation collection is new (see the add-migration skill).

**Prize places were never read back from the database:** `GetByIdAsync` loaded entrants, tables,
matches, the bracket, ring and chip detail but not `PrizePlaces`. The money window would have opened
with an empty list and the first save would have deleted the saved places, so the include is added -
which also means the payout panel now reads them after a restart.

**"Already paid" is a warning, not a flag:** the app records entry fees in hand
(`TournamentEntrant.EntryFeePaid`) but not a prize that has been handed out, so a *place* cannot be
marked paid. The window warns from what it can see - the event is Completed, so its places were
decided and may have been paid, or fees are already ticked - instead of pretending to know more. A
per-place paid tick would need a new column; it is not in this change.

**Test shape:** App tests use a real SQLite file: the preview numbers, a fee/host/places change on a
running event read back from a second context with the entrants, matches and bracket unchanged, the
replaced places, the two warnings, the 100% rule and the refused values, and the ring-game and locked
rows that do not offer the button.

## 2026-12-09 — merging two roster rows cannot rebuild a result

**The safe way to merge:** a match points at `TournamentEntrant.Id`, not at `Player.Id` (the two
player columns are entrant ids). So the merge moves `TournamentEntrant.PlayerId` and never touches a
match: the entrant keeps its id, its seed, its paid amount and its withdrawn flag, and every score,
table and bracket node that points at it still does. Rebuilding the entrant would have thrown that
away.

**Write on the tracked context, not a bulk update:** the app runs one singleton `DbContext` shared
with the tournament board, so `MergeAsync` loads the duplicate's entrants as tracked rows and sets
their `PlayerId` and `Player`. The first save then also updates the entrant objects the open board is
bound to, instead of leaving it showing the removed row until a reload.

**Why one event can block a merge:** two entrants for one player in one tournament means a match
between the same person. The merge cannot invent a result, and it cannot delete the second entry
without deleting its matches, so it leaves that event alone and reports the name. The duplicate row is
then kept - deleting it would trip the entrant's `Restrict` foreign key.

**Ratings:** `SeedingService` reads the rating through the entrant's `Player`, so a blank rating on
the kept row is what makes a merged player sort last. Filling only blanks (never overwriting) keeps
the merge from editing a rating the director set.

**Test shape:** Data tests use a real SQLite file and assert the moved entrant's id, the completed
match on it, the filled/kept ratings, the blocked event and the same-row refusal. App tests cover the
window's summary and button state, and the status line after a real merge.

## 2026-12-08 — a repair copy must outlive the clean-up

**Issue:** the copy a repair took was an ordinary backup, so `Prune` deleted it once twelve newer copies
existed. With a copy at startup, every ten minutes and at exit, that is about two hours - and a wrong
repair is usually noticed later than that.

**Fix:** `DatabaseBackupService.CreateBackup` takes `keepUntilAppCloses`. When it is set, the new path
goes into a static set that `Prune` skips. The set is memory only, so closing the app removes the
protection and the next start's clean-up treats the copy like any other - "until the app closes" is the
process lifetime, not a flag on disk that would need its own clean-up.
`DataCheckViewModel.RepairAllAsync` passes it for the copy it takes before its first write.

**Why not renumber or rename the file:** a separate name would need a rule for when it stops being
special, and a name on disk survives the close. A path set has no such state to get wrong.

**Test shape:** `CreateBackup_KeepsARepairCopyUntilTheAppCloses` uses a three-copy limit, takes a kept
copy, adds four newer ones, and asserts the kept copy still exists while three unkept copies remain.
It then calls `ForgetSessionCopies` (what the process exit does) and checks the next backup deletes it.
The data-check test asserts the repair's file reports as kept.

## 2026-12-08 — a repair must be undoable on the spot

**Issue:** the data check's "Repair all" wrote straight to the live database. The copy that could undo it
was the startup or ten-minute backup, so a wrong repair found during play could only be reverted by a
restore that also lost the play since that copy.

**Fix:** `DataCheckViewModel.RepairAllAsync` takes a `DatabaseBackupService` copy of `_databasePath`
before the first write, keeps its path in `LastBackupPath`, and adds it to the note the window shows.
The existing service gives the copy SQLite's backup API (so WAL pages are included), the usual
`backups` folder and the twelve-copy pruning.

**Order matters:** the copy has its own try. A null copy (no database yet) or a thrown copy stops the
repair with a note and leaves `LastBackupPath` null - no write runs without a copy that can undo it.

**Test shape:** one test checks the copy exists, holds the pre-repair state (both matches still on the
table) and is named in the note; one makes the copy fail by putting a file where the `backups` folder
belongs, then checks the database is unchanged. Temp root would have put `backups` in %TEMP%, so each
test now owns a folder next to its database.

## 2026-12-08 — a status check must only move forward

**What the four real flags were:** RR Robin and Rating Test were In Progress with every match still
Scheduled and no start time; DblElim Reset Test had five Completed matches with no timestamps at all;
Test Single Elim was Completed with one Scheduled match that no bracket node referenced. None was set
by hand - there is no manual status action; the app sets the status from play only.

**Why the old rule was wrong:** it compared the status with a status derived from *started* matches,
so a Completed match without timestamps read as "not started", and it read every match, including a
match left behind by an earlier bracket. It also flagged statuses that were ahead of the board and
"repaired" them backwards, which can undo a director's decision.

**The rule now:** derive progress from the matches the event still uses (bracket formats read only the
matches a node points at), count a Completed match as played even with no timestamps, and correct the
status only when the derived one is later in the flow (Not Started < In Progress < Completed).
`Repair` recomputes and refuses a backward move, so even a stale row cannot push a status back.

**Test shape:** the old "Completed with an open match goes back to In Progress" test was the bug, so it
was replaced by `AStatusAheadOfTheMatches_IsNeverMovedBack`, plus one test each for the no-timestamp,
stray-match and forward-completion cases.

## 2026-12-08 — the data check repairs only what is obvious

**Why it exists:** v0.65-v0.67 shipped three table-rule bugs. A database that lived through them keeps
their leftovers, and a re-run of the rules cannot clean them up. The check is a read-only scan with a
small, separate repair.

**Rules:**
- **Tables:** matches with a table that are not Completed and not byes, grouped by table. A bye is not a
  match on a table, and a finished match frees its table (the same rule the picker uses).
- **Feeders:** a Completed node whose feeder has a match that is not Completed and not a bye. The
  target's own match cannot legitimately exist before the feeder's result, so the result cannot stand.
  A phantom feeder has no match and is skipped.
- **Status:** read from the non-bye matches. No played match means nothing to compare, so the status is
  left alone (an empty or all-bye bracket is not flagged). Ring Game and Chip Tournament are skipped:
  their matches list is empty by design and their status comes from the game state.

**Locked:** the scan skips a locked tournament, and `Repair` refuses one too. The dialog says how many
were skipped. That keeps the lock's meaning: a locked record is final until it is unlocked.

**Repair and persistence:** the scan uses `GetIntegritySnapshotAsync` (AsNoTracking, split query: tables,
matches, entrants + player, bracket nodes + their match). A repair opens a fresh context, loads that one
tournament tracked, applies the repairs and saves. The tournament on the board keeps its tracked rows,
so a scan never disturbs it. `Repair` returns false when nothing changed, so "Repaired N of M" is
honest.

**Reopen side effect:** a feeder repair uses `ReopenMatch`, which increments `ReopenCount` and marks the
result as a dispute in the table history. That is correct: the result was in question. It also throws on
a locked tournament, which `Repair` has already filtered out.

**Test gotcha:** a seeded match needs real `TournamentEntrant` rows for both sides, because those columns
are foreign keys. Random Guids fail with "FOREIGN KEY constraint failed" at SaveChanges.

## 2026-12-08 — an update check must be quiet, and About was reading the wrong version

**Issue:** the app had no notice of a published release. Adding one also exposed a stale number: the
About window read `Assembly.GetName().Version`, which is the **fixed `<AssemblyVersion>0.70.0.0`**
in the csproj - while `<Version>` had been climbing to 0.79. So About said "Version 0.70" for ten
releases, and a check built on the same source would have offered every release as an update.

**Fix:** `AppVersion` reads `AssemblyInformationalVersion` (the SDK sets it from `<Version>`), strips
the `+build` metadata, and falls back to the assembly version only if that is missing. About now shows
0.80, and `UpdateCheckService` compares the release tag against the same number.

**Quiet failures:** `UpdateCheckService` catches everything and reports `Failed`; the view-model
changes the header only for a definite result (`UpdateAvailable` shows the button, `UpToDate` clears
it). `NoPublishedRelease` (GitHub's 404) and `Failed` leave the header as it is. That matters because
the check runs fire-and-forget from `MainWindow_OnLoaded` - awaiting it would put a 6 s timeout in
front of a window on a machine with no internet.

**GitHub API details:** the request needs a `User-Agent` (the API refuses requests without one) and
`Accept: application/vnd.github+json`; `/releases/latest` already excludes drafts and pre-releases.
The shared `HttpClient` has a 6 s timeout, and tests use an injected client with a stub
`HttpMessageHandler`, so no test touches the network.

## 2026-12-08 — the lock is a flag and a guard, not a hidden button

**Issue:** a Completed tournament still accepted writes: a finished result could be reopened, the
reopened match started and finished again, the event date corrected, an entry fee unticked, a table
added, a round start republished. Any of those could be a stray click, and none of them said so.

**Fix:** `Tournament.IsLocked` + `LockedAtUtc` (migration `AddTournamentLock`), with **Lock** offered
only while the event is Completed and **Unlock** while it is locked, both confirmed through
`IUserConfirmation`. `TournamentViewModel.RefuseEditWhileLocked()` is asked first by every command
that writes a result or a record (start, finish, date, fee, table, round start, ring/chip actions, and
the table assignment batch), and the rows follow the flag too: `MatchRowViewModel.CanReopen` and
`EntrantRosterRowViewModel.CanMarkPaid` are false, the date box and Add Table are disabled, and a
banner under the date says the record is read-only. `BracketGenerationService.ReopenMatch` throws for
a locked tournament as a second net, so a future caller cannot bypass the tab.

**Why manual, not automatic on completion:** reopening a completed match is a named, supported
workflow (v0.25 onward, and its whole test suite plays the event out and corrects it). Auto-locking
would make "reopen the final" start with "unlock, reopen, finish, lock again", and would surprise a
director who finished a match seconds ago. The lock is a decision the director makes about a finished
record. Restricting it to Completed keeps a running board from ever being frozen by mistake.

**Gotcha:** the create form fills the event date with today, so a "the date did not change" test must
type a different day. Asserting `null` passed until the test compared against the date that was
already there.

## 2026-12-08 — a season read must not hand the open tournament a second copy

**Issue:** the Players tab needs every event's entrants and matches, and the app shares one tracked
DbContext for its whole lifetime. Loading each tournament through the existing `GetByIdAsync` would
attach every bracket, table, prize row and match in the database to that context - including a second
copy of the tournament currently open on the board - so every later `SaveChanges` would have to
reason about all of them.

**Fix:** `ITournamentRepository.GetHistoryAsync` loads only what a season needs - entrants with their
player, matches with both sides' player - using `AsNoTracking()` and `AsSplitQuery()`. The Data test
loads one tournament tracked, calls the history, and asserts the change tracker still holds exactly
that one tournament and that the history rows are different instances. `AsSplitQuery` is the same
rule `GetByIdAsync` already documents: sibling collections fanned out in one join multiply rows.

**Rule choice:** an attendance is a table, not a roster spot. An event counts as attended once the
player has a match there (running or completed), so an entry for next week and a withdrawal before
play are entered-but-not-attended. A bye is never a result; a forfeit is, because the bracket gave it.

**UI note:** the drill-down reads on selection and again when the Players tab index becomes 0, so a
match finished on another tab is not stale. The read is version-guarded (`_historyLoadVersion`), since
selection changes during a roster reload can start two reads out of order.

## 2026-12-08 — a reopened result leaves no trace, so the table history needed a counter

**Issue:** the item was "per-table history - matches run, average duration, disputes - from
`Match.TableId`", and the first two fall out of the stored rows. The third does not: `ReopenMatch`
keeps the score and the timestamps on purpose (a correction is not a replay), and it clears
`IsForfeit`. After the corrected Finish the match is a normal Completed row, so no query can tell it
from one that was never questioned.

**Fix:** `Match.ReopenCount`, incremented in `BracketGenerationService.ReopenMatch` and mapped by EF
as a plain int (migration `AddMatchReopenCount`, default 0 for every existing row - an old database
simply reports no disputes, which is honest, because no earlier reopen was recorded). The table
history counts a match once if the count is above zero.

**Gotcha found by the new persistence test:** while a match is open for correction it is
`InProgress`, not `Completed`, so a history built at that moment does not count it yet. That is the
right rule - the result is not settled - but it is why the Data test has to re-Finish before it can
assert a dispute.

**Average rule:** reused `TournamentPaceService.MinimumCountedDuration` rather than a second
threshold, so the export and the PACE line cannot disagree about what a match length is.

## 2026-12-08 — "Next up" is the ready match, not the next box

**Issue:** the Display's Now Playing board answers what is on a table; a table with nothing on it just
reads "Open". Calling the next match therefore meant reading the bracket on the wall - worst on a
sixteen-player board, exactly when the room is waiting.

**Fix:** `DisplayWindowViewModel.RebuildNextUp` walks `State.Rounds` in board order and keeps the rows
where `Match is not null && IsStartable` - the same flag the operator's Start button uses, so a
placeholder box for a later round (no match to start) and a byed match stay off the list by
construction. On a numbered (modified) board the list is then sorted by `ApaMatchNumber`, because that
is what the room calls it by; the other formats keep board order (their numbers are null, so the sort
would be a no-op, and it is skipped). It is rebuilt from `RebuildBracket`, so every start, finish and
table pick re-reads it through the existing `State.Rounds`/`State.Tables` notifications - no second
timer to keep in step.

**Cap:** six cards with a computed "and N more waiting". The Display is a projector: the bracket below
is the complete picture, and a long list would push it off the screen.

**Rendering check:** the harness from the 2026-07-06 entry still works for a new section - real
`MainWindow`/`DisplayWindow` + view models over a scratch SQLite database, window shown off-screen at
`Left = -20000`, captured with `RenderTargetBitmap`. It caught nothing this time, but the Display's
stacked panels (live round, pace, schedule, Now Playing, Next Up) are exactly the layout where the
bracket can get squeezed, so it is worth looking rather than trusting the arithmetic.

## 2026-12-08 — A duplicate copies the setup, not the night

**Issue:** every weekly league re-enters the same tournament, and the tempting shortcut - a deep clone
of the tournament graph - would carry the matches and results with it, along with their entrant ids.
That is a second home for the same night, not next week's setup.

**Fix:** `TournamentViewModel.DuplicateTournamentAsync` builds a brand-new tournament from the
source's scalars and roster, copies the tables and prize places, and re-runs the same Core setup
creation uses (`StartRingGame`, `StartChipTournament`, the bracket/round-robin generators), so the copy
gets its own bracket rather than a second view of the source's nodes. Nothing played is copied: money
paid, withdrawals, chip snapshots, the ring/chip game log and published round starts all reset. Seeds
are copied where the format is seeded, so the field lays out as last week's did; Modified Single
Elimination keeps its own random draw.

**Detail:** a fresh Ring Game's ledger is *not* empty - it holds one buy-in entry per entrant, because
that is how the ring records the pot. The test asserts those entries carry no rack number instead of
asserting an empty ledger, which is what "no games played" actually means. The other trap is
`State.Rounds` holding every round of a bracket, not just the live one: take the first round's
startable match, don't `Single()` the collection.

## 2026-12-08 — A batch pick must not save (or notify) once per row

**Issue:** "Assign tables" sets `TableId` on several matches at once. The obvious route - assign
through `MatchRowViewModel.SelectedTableId`, which is what the picker's binding does - raises
`TablePicked` for every box, and that handler starts `SaveChangesAsync` on the shared context each
time. The loop is synchronous, so the second pick's save begins while the first is still running: EF
Core rejects a second operation on one context, and a round would write once per row even if it didn't.

**Fix:** `MatchRowViewModel.ApplyTableAssignment` writes the match and raises only the two property
notifications the row (and its ComboBox) need, and `TournamentStateService.AssignRoundTablesAsync`
applies every planned pick, refreshes every picker in place, and saves once at the end. The planning
itself is `TableAssignmentService.PlanAssignments` - pure, returning `(match, table)` pairs - so the
"never hand out a held table / never shuffle an existing pick" rule is tested without a window.

**Ordering:** `PlanAssignments` skips `match.IsBye` as well as anything already playing or picked. A
later-round box with no opponent yet is `IsBye` by definition, and giving it one of the few free
tables would starve a match that can actually start now. Tables are consumed in the order the caller
passes them (`TableLabelNumber`, so Table 2 before Table 10), which is the order the pickers list.

## 2026-12-08 — Archiving is a flag, not a move or a copy

**Issue:** "delete" was the only way to get a tournament off the Tournament tab's list, and it removes
the tournament's whole owned graph (`DeleteAsync` loads it and `Remove()`s it). One click on the wrong
row, or a delete the director regrets a minute later, took the bracket and every recorded score with
it; the only way back was a database backup, which also rolls back everything else done since.

**Fix:** `Tournament.IsArchived` (+ `ArchivedAtUtc`) is a flag on the tournament row. Archiving writes
those two columns, so the tournament, its bracket and its results never leave their tables, and
restore is instantaneous and lossless - the tests assert the match and entrant ids are identical
before and after a round trip. Two alternatives were rejected on purpose: copying the tournament into
an archive table would give the same results two homes and two id spaces, and moving its rows would be
the same delete with extra steps (and would break every foreign key pointing at those ids).

**The hiding is a view concern, not a query one.** `GetAllAsync` still returns archived rows, because
restore needs the row loaded and the board only ever shows what is selected; the Tournament tab's
`ICollectionView` filter excludes archived rows from All and every status choice and shows them only
under the new Archived choice. Archiving the tournament on the board also clears the board, otherwise
the Display would keep projecting an event the director just put away.

**Test note:** the view-model tests drive the real `ICollectionView`, and that view is owned by the
thread that created it - an `await Task.Delay` in the middle of a test resumes on another pool thread,
and the next `LoadTournamentsAsync` then throws "does not support changes to its SourceCollection from
a thread different from the Dispatcher thread". Order the test so list reloads happen before any
delay, and only poll for async board loads afterwards.

## 2026-12-08 — A date is a label, not a reason to redraw the bracket

**Issue:** the event date was editable only through Tournament Settings, and that form is offered only
while a tournament is Not Started - its save runs `ClearTournamentContent` and rebuilds the whole
thing, bracket included. The date exists to be printed on results, and the moment it most matters is
*after* the event has been played, when the settings form is no longer reachable at all. The v0.71
export then printed "not recorded" for exactly the events that had a result sheet.

**Fix:** a second, deliberately separate field on the Tournament tab (`ActiveTournamentEventDateText` +
`SaveEventDateCommand`) that assigns `tournament.EventDate` and saves - nothing else. The duplicate
field is the point, not an oversight: reusing the settings form's save would rebuild a bracket that is
mid-play. The tests assert the bracket's node ids, the match ids and the in-progress status survive the
save, because "it only writes the date" is the whole guarantee. The same reasoning as
`PublishRoundStart` on the live panel: an operational label gets its own small write, rather than a
trip through the form that owns the tournament's structure.

## 2026-12-08 — A pace figure needs a basis, or it is just a number

**Issue:** "are we running late?" has two tempting shortcuts, both wrong. A fixed match length (say
30 minutes) ignores that an 8-Ball race and a 9-Ball race are different games, and the published round
limit is a *deadline*, not a duration - comparing the clock to it says the round is late at the start
and never says by how much work remains.

**Fix:** `TournamentPaceService` measures the average from this event's own finished matches
(`FinishedAtUtc - StartedAtUtc`), divides the matches still to play across the tables for the waves
left, and projects `now + waves x average`. Forfeits are excluded (no elapsed play) and so is anything
under a minute (a mis-started match is not a match length) - `Match.IsForfeit` and
`MinimumCountedDuration` exist for exactly those two cases. The late figure compares the *live round's*
remaining matches projected the same way against that round's sudden-death time, and only once the
round has actually started: before the published start nothing has slipped yet. Before the first match
finishes there is no average at all, so the projection is null and the line stays hidden - a blank
line is more honest than an invented one.

**Why it lives in Core:** it is pure (`Project(tournament, now)`), so the arithmetic is tested without
a window or a waiting clock, and the Display's once-a-second tick just re-projects. The estimated
finish moving later while nothing finishes is intended: a stalled room should see the number move.

## 2026-12-08 — An export is a projection, never a second implementation

**Issue:** the final results, the standings and the round table sheet each already exist on screen,
computed by different services per format (bracket placements, Round Robin ranking, Ring net, Chip
elimination order, and the tab's own sheet rows). An exporter that recomputed any of them would drift
from the panels the first time a tiebreak changed, and the director would be handing out a sheet that
contradicts the screen.

**Fix:** `TournamentExportService` only formats. Final results come from
`PrizePayoutService.ComputeFinalResults`, standings from `RoundRobinStandingsService` /
`RingGameService` / `ChipGameService`, and the sheet is built by the app from the tab's own
`RoundTableSheetViewModel` rows and handed in as an `ExportTable`. A section is offered only when its
builder returns something, and the dialog explains the absence in the row itself ("Finishing places
appear once the deciding match is recorded", "Only Round Robin, Ring Game and Chip Tournament keep
standings") rather than hiding it - a missing checkbox reads as a missing feature.

**Format decisions worth keeping:** one CSV file per section, not one file with three tables (no
spreadsheet imports stacked tables cleanly, and a director opening `...-standings.csv` expects one
header row); UTF-8 with a BOM because Excel misreads accented names without it; RFC 4180 quoting
only where needed; and the HTML is self-contained with inline CSS and `@media print` rules, since the
page is opened from disk with no network - the browser's own Ctrl+P is the print path, so there is no
Windows print dialog to build or theme.

**The event date is a column, not a display tweak.** `CreatedAtUtc` is when the tournament was set up
(often a week before the event), so exports that printed it would carry the wrong day. `EventDate` is
a nullable `DateOnly`, typed in the user's own date format like the round schedule's times (not a
`DatePicker`: WPF's picker draws its text field from the system palette and stays white in dark mode,
which is the exact inconsistency the theming rules exist to prevent). Empty stays empty - the export
says the date was not recorded instead of substituting the creation date silently.

## 2026-12-08 — A walkover is a match the bracket still has to play

## 2026-12-08 — A walkover is a match the bracket still has to play

**Issue:** a player leaving mid-event had no representation at all. The only workaround was to type
a score for a match nobody played, which wrote a result - and a game difference - into the bracket,
the standings and the prize list. On double elimination it also gets the drop wrong: the entrant
loses the losers-bracket match they never reached.

**Fix:** model the entrant (`TournamentEntrant.IsWithdrawn`) and the result (`Match.IsForfeit`) rather
than inventing numbers, and route the walkover through the same advance a played result uses
(`BracketGenerationService.AdvanceFrom`, extracted from `ApplyMatchResult`). The subtlety is the
sweep: forfeiting a winners-bracket match hands the opponent a win, and `ApplyMatchResult` may then
create the match the withdrawn entrant would have dropped into - a match with no opponent, which is
another walkover. So `EntrantWithdrawalService.ForfeitOutstanding` repeats until no unfinished match
holds a withdrawn entrant, and it must also run after *every* recorded result, because a third
party's later win is what materialises the next walkover. Round Robin is the same idea with a
different shape: the remaining matches are settled (a win and a loss, no games) and the format
completes once nothing is left. Consequences worth keeping: reinstating an entrant does not erase
the forfeits already recorded (reopen one to correct it), `ReopenMatch` clears `IsForfeit`, and a
withdrawal is refused once the tournament is completed.

**Layout gotcha:** the first version added "Forfeit - no score" as a third line in the operator box
and as a line in the Display card. Both boxes are a fixed height (the board's layout is geometry,
not a stack), so the render clipped the text at the box edge. The operator footer has a slot that is
empty on a walkover (no `StartedAtUtc`), so the note and "Finished in mm:ss" share it
(`ShowFinishedDuration`); the Display has no footer line at all, so the walkover gets a chip in the
row gap above the card, where the sudden-death chip already lives (a forfeit is completed, so the
two can never collide). Rendering the window off-screen is what caught this; the tests could not.

## 2026-12-08 — A backup taken only at startup protects yesterday

**Issue:** `DatabaseBackupService` ran once, during startup, and kept five copies. A crash or a
bad edit at 7pm lost the whole evening, and the restore that fixed it rolled back to the morning.

**Fix:** split the *policy* from the *copy*. `Services/BackupSchedule` is a pure object (interval,
next-due, clock) tested without files; `App` ticks it once a minute from a `DispatcherTimer`, copies
on a background thread, and skips a tick if the previous copy is still running, so a slow disk can't
stack copies. One more copy is taken on exit (the day's last results are the most valuable, and the
app is otherwise idle), and retention went from five to twelve so twelve intervals and a startup
copy cover a full event day without overwriting the morning. A clock that jumps backwards just
defers to a later tick rather than copying in a loop.

## 2026-12-08 — A score far above the race is a question, not an error

**Issue:** Finish accepted any two non-negative numbers. A 51 typed for a race to 5 set the wrong
winner, and every later round inherited it.

**Fix:** `Core/Services/MatchScoreGuard` owns the rules: a tie and a negative score are refused with
a message (the tie message moved out of `BracketGenerationService`, which now takes it from the
guard so both paths say the same thing), while a score far above the game's range - 15 games for
8/10-Ball, 75 points for 9-Ball, which APA scores by points - raises a confirmation through
`IUserConfirmation` instead of a refusal. A prompt rather than a hard cap because a director may be
running a longer race than the app assumes; the point is that a 51 has to be meant. Only two scores
for a game format are guaranteed sane, so the guard is a range check, not a game-by-game model.

## 2026-12-08 — A round of tables is a list job, not a map job

**Issue:** the board is a map: a round is a column of boxes, and on a big bracket or a multi-band
double elimination most of it is off-screen or dimmed. Assigning a whole round's tables and starting
the matches that are ready meant finding each box in turn, and nothing on the operating tab answered
"which table is free right now?" - the pickers did, one box at a time. The table rules were sound
since v0.67; the workflow around them was not.

**Fix:** `RoundTableSheetBuilder` derives a round table sheet from `State.Rounds` and the live stage,
so it needs no new state: unfinished matches in match order (APA numbers where the board has them),
numbered over the *whole* round before filtering, so a finished match leaves a gap instead of
renumbering the boxes under the director's hand. The rows wrap the board's own `MatchRowViewModel`
instances, which is the whole trick - a pick on the sheet is the same pick on the box, and the sheet
inherits the exclusivity, the clear and the move without a second implementation of any of it. The
table strip comes from `TableAssignmentService`, the same rule the picker lists from.

Two details worth keeping: the strip is replaced in place (`UpdateTables`) on a pick rather than
rebuilding the sheet, because rebuilding the item collection while the picker's own selection is
committing is the v0.66 trap; and the row's "Table 2 · 07:12" line is computed from two
non-notifying properties, so the row subscribes to the board row's `ElapsedLabel`/`TableLabel`
changes - the state service's per-second `Tick` is what makes the sheet's clock run.

## 2026-12-08 — A second copy of the app could write the same database

**Issue:** nothing stopped the app running twice. Two windows on one `tournaments.db` race each
other: SQLite allows a single writer, so a pick or Finish in the second copy fails with "database is
locked", and the copy the director isn't watching looks like it silently lost the work. It also runs
the startup backup and migrations twice.

**Fix:** `Services/SingleInstanceGuard` holds a named mutex for the app's lifetime, taken as the first
thing `OnStartup` does - before the backup and the migration, so the second copy never reaches the
database. `Services/RunningInstanceWindow` then finds the running copy's main window by exact title
(not `Process.MainWindowHandle`, which can answer with the Display window and is cached), restores it
with `SW_RESTORE` if minimized, and hands it focus with the `AttachThreadInput` trick (Windows only
lets the foreground process hand focus over, and a copy launched from a terminal isn't it). The
second copy exits 0.

Two traps worth keeping: `WaitOne(0)` rather than `new Mutex(initiallyOwned: true, ..., out createdNew)`,
because a mutex left by a killed copy still exists but is unowned - `createdNew` would refuse to
start even though no window is running; `WaitOne` raises `AbandonedMutexException` and takes
ownership instead. And a mutex is re-entrant for its owning thread, so the guard's `TryAcquire` is
idempotent and the tests hold the lock from a second thread.

## 2026-12-08 — A table is held by any unfinished match, not just one being played

**Issue:** v0.66 made a pre-round pick exclusive in the picker, but the same rule was written out
in three places and two of them disagreed. `Start` looked only for another match *InProgress*, so a
duplicate pick that got past the picker (old data, a hand-edited board) started a second match on
one table. `Reopen` kept the finished match's `TableId` as history - right for the box's record, but
it made the match hold that table again, and a finished match frees its table, so another match may
have been given it in between: reopening put two unfinished matches on one table.

**Fix:** `Core/Services/TableAssignmentService` now owns the rule (`HoldsTable`: `TableId` set and
`Scheduled` or `InProgress`; `FindHolder(tournament, table, exceptMatchId)`), and the picker, Start and
Reopen all call it. Start's refusal names the holder and how to free it instead of saying only "in
use". Reopen releases the stale table rather than blocking the correction - a director fixing a bad
score should not have to hunt for whichever table got reassigned, and the box's own picker can give
it a table again.

Two gaps on the picker side fixed with it: the picker has no blank entry, so a mistaken pre-round
pick could only be swapped, never given up (Clear now releases it and refreshes every other box);
and a running match had no picker at all, so a broken table could not be worked around (the
in-progress row's table is now a picker, and a move leaves `StartedAtUtc` alone). `TableLabel` had to
become a settable, change-notifying property for that: the board is not rebuilt on a pick (rebuilding
it mid-selection is the v0.66 trap), so the row updates its own label and the service notifies the
Display, whose Now Playing cards read the assignment from the match rather than from `Rounds`.

## 2026-12-04 — A picker must not be refreshed while it is committing the pick

**Issue:** with the pick saving on pick, it still vanished: the box went back to blank, nothing
reached `tournaments.db`, and the other boxes still offered the table. The pick itself had gone
through - a status-line probe showed the handler running with the right `TableId` - and then the
handler's own work undid it. `RefreshAvailableTables` handed the picking box a fresh `ItemsSource`
from inside the ComboBox's selection change, so WPF re-resolved the selection against the new list
while the old one was still being committed and wrote that half-made state back through the
`SelectedValue` binding: `Match.TableId` ended up cleared, or set to an id that matched no item in
the list, which is exactly what a blank picker looks like.

**Fix:** `RefreshAvailableTables(skip)` leaves the row that raised `TablePicked` out of the
refresh. It loses nothing - its own table is in its list before and after the pick, only the *other*
boxes have an entry to drop - and the box still mid-gesture is never touched.
`TableAssignmentAvailabilityTests` covers the service side (the pick is saved, the other box's list
drops it); the skip itself is a UI-ordering concern and is asserted there too.

## 2026-12-04 — Pin-AppWindow matches by title, so two instances on screen send clicks to the wrong one

**Issue:** several rounds of "the pick still doesn't save" were really the installed v0.65.2 copy
being driven. `Pin-AppWindow` takes `-Title`, not `-Handle`, and a PowerShell *function* quietly
collects unknown named arguments into `$args` rather than failing, so `Pin-AppWindow -Handle $h`
silently pinned whichever "Pool Tournament Manager" window it found first. Clicks then landed in the
installed app's memory (by design of v0.65.2 its picks never persist), its board was what got
screenshotted, and the debug build under test sat behind it - with nothing in the helper complaining.

**Fix:** close every other instance before pinning (`Get-Process PoolTournamentManager.App |
Stop-Process`) and check the pinned window's owning pid is the process just started. When a
persistence question is decided from the database, copy `tournaments.db` **and**
`tournaments.db-wal` at the moment of reading: EF's writes sit in the WAL, and a copy taken before
the pick reads the old rows.

## 2026-12-04 — The table picker's drop-down belongs to a different window

**Issue:** picking a table from a match box's drop-down before the round started left the picker
blank, so no match could be started (Start answers "Assign a table before starting this match.").
The picker's binding was fine - a probe wrote `Match.TableId` from the same ComboBox in a plain
window - and the same choice made with the arrow keys and Enter stuck, which is what hid the real
problem: it was the *mouse click on the item* that was lost.

**Fix:** a `ComboBox` hosts its drop-down in a popup window of its own, so its items are not visual
descendants of the bracket `ScrollViewer`. The ancestor walk in
`BracketPanZoom.IsInteractiveOrigin` - the guard that keeps a pan off score boxes, pickers and
buttons - climbed to the drop-down's `PopupRoot` and stopped there, so the press read as a grab on
empty board and `BeginPan` captured the mouse on the `ScrollViewer`. A captured mouse delivers its
release to the capturer, so the `ComboBoxItem` never saw the mouse-up and the choice was thrown away
when the popup closed. The guard now returns true for a press whose `PresentationSource` is not the
`ScrollViewer`'s, i.e. anything arriving from a popup (another window) - which also stops
click-to-trace treating that press as a click on the canvas. Detached trees (the existing unit
tests) report no source at either end, so they fall through to the walk exactly as before. The
regression test needs a real window, because a drop-down cannot open without one: it shows an
offscreen `Window`, opens a `ComboBox`, and presses its first item.

## 2026-12-03 — A moved round start drags the later rounds along

**Issue:** the schedule boxes each edited one stage, so moving a round's published start left every
later round on its old time. A sheet laid out with fixed gaps between rounds then contradicted
itself: the Display kept announcing the sudden-death times the later rounds used to run to, which is
exactly the number the room is playing to.

**Fix:** `RoundScheduleService.ShiftLaterStarts` moves every stage after the edited one that already
has a `RoundScheduleEntry` by the delta, and `PublishStartAsync` - the single save behind both the
live box and the upcoming rows - calls it before the one `SaveChangesAsync`. Two deliberate limits:
only later stages move (earlier rounds have already been played to their own times), and a later
stage with no published start stays unscheduled, so typing a first start schedules one round rather
than back-filling the evening. A first-time start has no previous value, so there is nothing to
shift. The Display needed one more thing: its strip is rebuilt from the tournament's schedule only
when `ActiveTournament`/`Rounds` change, and a start is neither, so `TournamentStateService` now
raises `RoundScheduleChanged` and `DisplayWindowViewModel` rebuilds on it - otherwise the corrected
times waited for the next match to start. Rebinding the whole `Rounds` collection instead would have
thrown away any score the director was part-way through typing.

## 2026-12-03 — A round start is editable from the board, not just the settings form

**Issue:** the round schedule could only be set on the Tournament Settings form, whose Save path
requires a NotStarted tournament (`CanEditSelectedTournament`). Mid-tournament, a missing or wrong
start was unfixable without finishing the event, even though the live-round panel already knew
exactly which stage was live.

**Fix:** `LiveRoundMonitor` now also exposes the live `RoundStage`, so `TournamentViewModel` can
find that stage's `RoundScheduleEntry` (creating one with `TrackNew`, removing it with
`TrackRemoved`) and `SaveChangesAsync` it from the panel's own Save button. The typed start is
parsed by `RoundScheduleRowViewModel.TryParseStart`, the formats the settings form accepts, now
static so both callers share one rule set. The box only re-reads the published value when it is
empty or still shows the last-loaded value, so a rebuild or tick cannot overwrite half-typed text;
a successful save normalizes it to "M/d h:mm tt". One trap found by the tests: clearing an entry
that was only ever added in memory throws `DbUpdateConcurrencyException` (DELETE affects 0 rows),
so the clear test publishes through the editor first - the app never hits this, because a loaded
tournament's entries always exist in the database.

## 2026-12-03 — One live-round clock for both screens, and the flags on both boards

**Issue:** v0.61.3 gave the Tournament tab its own copy of the live-round projections and its own
`DispatcherTimer`, duplicating `DisplayWindowViewModel` line for line; and the sudden-death flags were
still Display-only, so the director could see the countdown on the operating screen but not which
matches were under sudden death.

**Fix:** `LiveRoundMonitor` now owns the single `RoundScheduleService.FindLiveRound` call, the
one-second clock and every projection (`LiveRoundCountdown`, `IsLiveRoundApproachingSuddenDeath`,
`LiveRoundWarningText`, ...). Each view model exposes one as `Live` and keeps thin delegating
properties, so every existing binding and test name (`display.LiveRoundCountdown`, ...) still works;
the monitor's `PropertyChanged` is forwarded verbatim, because its property names match the view
models'. `Refresh(tournament, board)` takes the window's own `BracketLayout`, because a rebuild
replaces the board and the flags must land on the new one - that is also why the operator board was
never flagged before: `MarkSuddenDeath` was simply never called on it. `EditableBracketBoxTemplate`
now carries the same chip as `BracketBoxTemplate`. Start/stop still happens on window Loaded/Closed.

## 2026-12-03 — The live round follows the table, not the printed order

**Issue:** `RoundScheduleService.FindLiveRound` returned the first printed stage with an unfinished
match, so starting a Winners Round 2 match while Losers Round 1 was live (with none of its matches
on a table yet) left the panel naming Losers Round 1: the wrong round, and the sudden-death flags
never reached the match actually being played. The board offers **Start** on any stage whose
entrants are known, so this is reachable in ordinary use.

**Fix:** `FindLiveRound` now looks for a match `InProgress` across every stage first, and only falls
back to printed order when nothing is on a table. When two stages are under way at once the earlier
printed one wins, so the answer cannot jump between them as matches are started. That rule also
gave the new upcoming editor its boundary: `RoundScheduleService.UpcomingStages` lists the stages
after the live one that still have work (a stage already played out early is skipped), and
`TournamentViewModel.RebuildUpcomingRoundStarts` keeps one `UpcomingRoundStartViewModel` per stage,
reusing the row while it exists so half-typed text survives a board rebuild - the same loaded-text
rule as the live box. Both editors publish through one `PublishStartAsync`, so clearing a published
start removes the entry in both places.

## 2026-12-03 — The live round belongs on the operating screen, not just the Display

**Issue:** the live round, its countdown and the ten-minute warning only existed on the Display
window, so the director working from the Tournament tab could not see how long the round had left
without looking at the second monitor.

**Fix:** `TournamentViewModel` carries the same live-round projections as `DisplayWindowViewModel`
(`LiveRound`, `LiveRoundCountdown`, `IsLiveRoundApproachingSuddenDeath`, `LiveRoundWarningText`, ...),
built by the same `RoundScheduleService.FindLiveRound` call over the same matches and refreshed on
every board rebuild, so the two screens cannot drift apart. The countdown ticks on its own one-second
`DispatcherTimer`, started from `MainWindow`'s Loaded and stopped on Closed - a view model built
without a window (tests, DI's temporary instances) never leaves a timer running. The tab's XAML
gained a new `Grid.Row="3"` panel above the bracket, which moved the bracket/round-robin/ring/chip
views down one row and the prize-payout panel to row 5. The operator's board deliberately does not
receive `MarkSuddenDeath` flags: those stay Display-only, as `BracketTemplates.xaml` documents.

## 2026-12-03 — Warning before sudden death is a window, not a one-off announcement

**Issue:** the Display counted down to sudden death but gave the room no cue to wrap up, so the
first thing anyone noticed was the panel turning red.

**Fix:** `LiveRoundSummary.WarningWindow` (ten minutes) and `IsApproachingSuddenDeath(now)` define the
banner's window: from ten minutes before the round's sudden-death time, and only once the round has
officially started, so a limit shorter than ten minutes can't warn while the round is still waiting
for its start. It ends at the deadline, where `IsSuddenDeath` takes over and the panel goes red -
the banner and the red countdown are never on screen together. `WarningText` reuses the countdown's
whole-second arithmetic ("sudden death in 9:42") and the one-second tick notifies it, so the banner
counts down rather than showing a stale "10 minutes". The amber `WarningBrush`/`WarningTextBrush`
are defined in every palette; the palette test only enforces key parity, so the amber was chosen to
clear each scheme's card colour by eye rather than measured the way the bracket dim opacities are.

## 2026-12-03 — A published round before its start is waiting, not counting down

**Issue:** the live-round panel counted from the published start plus the normal time limit whether
or not that start had arrived, so a round scheduled for later in the day opened on a countdown to a
deadline that was not running yet. Found in the real UI check of v0.61: a 9:00 AM round at 8:00 AM
showed "5:10:43 until sudden death" instead of saying the round had not begun.

**Fix:** `LiveRoundSummary.IsWaitingForStart(now)` gates the countdown. Before the official start the
panel reads **Waiting for start** - at 26px rather than the countdown's 40px, because it is words not
digits - and the caption names the published start; from the start on it counts down as before and
turns red at the deadline. `DisplayWindowViewModel.IsLiveRoundWaiting` is notified from the same
rebuild and one-second tick as the other live-round state.

**Verified in the running app** on a seeded Modified Single Elimination bracket (8 players, 225-minute
limit): waiting, counting (3:12:10) and sudden death (red panel, SUDDEN DEATH, all four unfinished
round-1 boxes flagged, later rounds clear). Two UI-automation traps worth remembering: the main
window's position persists between runs, so a relaunch can put every click in the wrong place unless
the window is pinned with `MoveWindow` before coordinates are read; and the mouse wheel over the
bracket zooms rather than scrolls - panning is a drag - so "scroll to see the rest of the board" has
to be a drag.

## 2026-12-03 — Which APA round is live is derived from the matches, not stored

**Issue:** the round schedule published one start per printed stage, but nothing said which stage was
being played, so the Display board could only list the times - it could not count down the deadline
that matters, or point at the matches sudden death applies to. Storing a "current round" would have
needed its own control for the director to advance, and would drift the moment a match was reopened or
a round finished early.

**Fix:** `RoundScheduleService.FindLiveRound` walks the printed stages in sheet order and takes the
first one whose nodes are not all decided - a round can't start until the one before it has finished,
which is the rule the APA runs the event by - returning the stage plus the ids of its outstanding
nodes. A stage the bracket doesn't have is skipped rather than announced as live, and a node whose
slots both ended in a bye counts as decided (it will never get a match, so it can't hold the round
open). The Display window's `LiveRoundSummary` adds the published start, the sudden-death time and a
countdown against an injectable clock, so the countdown is testable without waiting for a real minute
to pass. Its `DispatcherTimer` is started on window `Loaded` and stopped on `Closed`, because the view
model is a transient: a timer started in the constructor would outlive a closed Display window and
keep counting for a board nobody is looking at. The sudden-death flag rides on
`PositionedMatchViewModel` and is set by `BracketLayout.MarkSuddenDeath` from the Display side only -
the operator's board shares the box template but never sets the flag, so the same board isn't flagged
for the director who already called it.

## 2026-12-03 — WPF screenshots came out blank white until hardware acceleration was off

**Issue:** driving the running app, `CopyFromScreen`, `PrintWindow` and a `CAPTUREBLT` BitBlt all
returned the window frame and title bar but a blank white client area, while UI Automation showed the
full tree laid out correctly (tabs at their real rectangles, header buttons, the tab page). The content
was there and interactive - only the pixels were missing - because WPF composes its content through
Direct3D and this desktop's screen capture does not pick that surface up.

**Fix:** for the capture session only, set
`HKCU\Software\Microsoft\Avalon.Graphics\DisableHWAcceleration = 1` (DWORD) and restart the app; the
screenshots then show the real UI. Remove the value afterwards so the app goes back to hardware
acceleration. Taken with the `run-app` skill's DPI-aware pin/capture routine, this got the round
schedule panel and the Display window's Round Schedule strip verified visually. General lesson: a
blank capture of a WPF window is not evidence of a blank UI - check the automation tree before
chasing a rendering bug.


## 2026-12-03 — APA rounds start together, so they need one schedule, not one per match

**Issue:** the APA schedules a team tournament by round: every grouping plays its winners round 1
at the same published time, and the sudden-death mark (3 h 45 m for 8-Ball, 3 h for 9-Ball) is
measured from the round's start, not from each match. The app only timed individual matches
(`Match.StartedAtUtc`), so there was nowhere to say when a round officially started, and no way to
publish the sudden-death time the director needs mid-event in the first place.

**Fix:** `RoundScheduleEntry` stores one official start per printed stage - keyed by the bracket
side and round number the board already uses, so it survives a bracket regeneration - in local wall
clock (a published start is a time of day, not a UTC instant), cascade-deleted with its tournament.
`Tournament.SuddenDeathMinutes` is the round's normal time limit, and
`RoundScheduleService` prefills the APA's published limit for the game, computes the sudden-death
time (start + limit). Picking the team format or the game prefills the limit from the APA's
published default, so a new 8-Ball tournament can't sit silently with sudden death off; a custom
limit is kept. The Tournament Settings form edits both for Modified
Single Elimination only, and the Display window shows the published schedule read-only - the APA's
sudden-death *scoring* rules (a two-point rack, doubled points) stay at the table, because a match
here is recorded as one final score, not per rack.


## 2026-12-03 — A section heading carried off the board by the column close-up

**Issue:** With Unfinished only ticked, the board's "Winners Bracket" heading disappeared while the
winners side itself was still on it (WB Round 3 onwards). `HideCompleted`'s close-up mapped every
section heading's old left edge through the same gap map the boxes use, and that map treats anything
left of the first surviving column as shifted by that column's *whole* move - so the heading anchored
at column 1, with columns 1 and 2 played out and column 3 the first one left, went to
`24 + 336 - (24 + 3 * 336)` = -648 and was clipped off the canvas. The round headings never showed
it because an emptied column takes its heading with it; only the section names outlive the column
they were anchored to.

**Fix:** a section heading is snapped with its column instead of mapped through the gaps: it moves
onto the first surviving column at or after its own left edge - exact for a column that survived, the
next one along for a column the close-up removed - so the winners name stays over the winners band
and the losers name over the losers band. `SectionLabels_FollowTheirBandsWhenTheColumnsUnderThemCloseUp`
covers the case where both bands have lost their first columns. Checked in the running app on the live
`test live` board, where the heading comes back over WB Round 3.

## 2026-12-02 — A bowtie bracket can't draw drop lines, so the board became two bands

**Issue:** the bracket canvas laid the losers bracket out as columns to the *left* of the central
first winners round, running outward, with the winners bracket running rightward from the same
centre. Every winner-to-loser hand-off therefore had to cross the winners columns to reach its losers
box: a first attempt either merged the drop into the winners-side elbows (both used the same channel
through the column gap) or cut straight through the round-1 column. The losers side read as a
separate bracket because, visually, it was one - there was nothing connecting to it.

**Fix:** lay the board the way it is printed - winners band on top, losers band below, both running
left to right - and route cross-side links out of the feeder's right edge, down the channel beside
its column, across the clear corridor between the bands, down the channel beside the target's column,
into the target's own row gap and so into its top (or its underside, when the target is higher up).
Two general rules came out of it: keep every horizontal leg of a connector inside a row gap and every
vertical leg inside a column gap, and a link can span any number of columns without crossing a box;
and a test asserting "no connector enters any box's interior" (plus "no two boxes overlap") is a
cheap, complete check of a purely geometric layout - far better than eyeballing screenshots at 58%.
One trap worth recording: slotting the losers consolidation round *between* two source-aligned
columns with a half-column step does not work here, because half the column stride (150px) is under
the box width (232px), so the round overlaps the boxes on both sides.

## 2026-12-02 — A ListBox row's CheckBox swallows the click

**Issue:** while driving Tournament Settings through synthetic input, clicking an entrant's
checkbox (and pressing Space on the focused row) only *selected* the row - no tick appeared, so
"Create Tournament" silently did nothing: no status message, no database write. The markup is a
plain `<CheckBox IsChecked="{Binding IsSelected}" />` inside a `ListBox.ItemTemplate`, so the
ListBoxItem handles the mouse-down to select itself and Space goes to the item rather than the box.

**Fix:** click the row, press `TAB` (focus moves into the template's CheckBox) and then `SPACE` to
toggle it. When a scripted sequence has to tick a list of boxes, follow that click → TAB → SPACE
rhythm and screenshot afterwards: a highlighted row is not a ticked box.

## 2026-12-02 — Palette colours need measuring, not eyeballing

**Issue:** BCA Classic shipped with `AccentPrimaryBrush` `#FFFFFF` and `TextPrimaryBrush` `#F5F5F5` -
a 1.09:1 pair. Every brush was present, the scheme "worked", and the only symptom was emphasis not
reading as emphasis: a winning name and a selected tab looked like ordinary text. That's the failure
mode colour pickers hide - two swatches look different side by side and identical as 12px text.

**Fix:** Body text dropped two steps (`#B4B4B4`/`#8C8C8C`) so the accent stays the brightest thing in
the scheme at 2.07:1, and `PaletteDictionaryTests` now measures every palette: WCAG contrast for the
caption-on-accent pair and body/secondary text on their real backgrounds, plus an accent-vs-body-text
separation rule (1.5:1 contrast *or* 0.30 saturation difference). The "or saturation" half matters:
a bright accent on a dark scheme can never get more than ~1.4:1 over near-white body text (the
Nineball Tour's yellow vs `#F7F7F5` measures 1.33), so a contrast-only rule would either fail a
genuinely fine scheme or push everyone towards mid-grey accents.

**General rule for this app:** if a palette brush is used as a *foreground* for emphasis, check it
against `TextPrimaryBrush`, not just against the background - and if the scheme is monochrome, keep
body text well below the accent's lightness rather than dimming the accent.

## 2026-12-02 — A missing palette brush fails silently, so pin the key set with a test

**Context:** The app went from two palettes to eight (v0.46-0.47). The dangerous failure mode isn't a
missing palette *file* - that throws and is obvious - it's a palette that's missing one **brush**:
`{DynamicResource CardBackgroundBrush}` with no such key resolves to nothing, silently leaving the
property at its default. The symptom is one black-on-transparent strip in one window, in one scheme,
that nobody notices until a tournament night.

**Fix:** `PaletteDictionaryTests` reads each `Themes/Palette.*.xaml` with `XDocument` (no WPF
`Application`, so it runs in the ordinary test host) and asserts every one declares the same `x:Key`
set, with the missing/extra names in the failure message; it also checks every `ThemeMode` resolves
(via `ThemeService.ResolvePaletteSource`) to a file that exists, and that no palette file ships
unreachable. Two things to remember if this is ever copied:

- **Guard against a vacuous pass.** If the XAML scan broke, every key set would be empty, compare
  equal, and the test would pass while checking nothing - so it asserts a minimum key count and that
  three known keys are present, and each finding was confirmed by deleting a brush and watching the
  test fail.
- **Copy the files, don't walk up the tree.** `AppContext.BaseDirectory` is not guaranteed to be
  under the repo (an alternate `OutDir` isn't), so the test project includes the palette XAML as
  `Content` with `CopyToOutputDirectory` and reads them from `Themes/` beside the test binaries.

**Palette notes from the league-inspired schemes:** an accent used for *small text* can't be the
brand's own colour on a dark background - the USA Pool League/Tour de France-style deep red is
illegible on navy, so those schemes lighten the accent (`#FF7A8A`) and keep the brand hue for
`AccentSecondary`. The strictly monochrome BCA scheme uses white as `AccentPrimary` with a near-black
`AccentPrimaryText`, which is the only way to be both "no colour" and still have button captions
readable.

## 2026-12-02 — A third palette: three traps in a live theme swap

**Context:** Added a selectable Slate scheme (v0.46) so the app is no longer limited to following
Windows light/dark. Adding `Themes/Palette.Slate.xaml` itself is mechanical (same twelve brush keys,
different colours) because everything themed is a `DynamicResource`; the interesting parts were all
in `ThemeService`:

- **The title bar is not a resource.** `ApplyTitleBar` decided light-vs-dark caption from a bare
  `_isLight` flag that mirrored the Windows setting. A pinned scheme needs the flag to come from the
  *chosen mode*, not the OS: Slate is dark, so resolving it as light would have painted a light
  caption above a dark window. Resolve it from the mode (`Light` -> light; `Dark`/`Slate` -> dark;
  `System` -> the registry), and keep reapplying to every open window if any window can be created
  after the last apply.
- **Only "Match Windows" may react to `UserPreferenceChanged`.** The handler used to apply
  unconditionally, which with a pinned scheme means the OS flipping to dark silently overrides the
  operator's choice the next time Windows does anything to the theme (and, worse, the change looks
  like a bug because nothing in the app was touched).
- **Don't persist until `Start()`.** `SelectedOption`'s setter persists, and DI resolves the service
  (and the view-model that holds it) before `Start()` runs - while tests construct it with a
  throwaway path. Guarding the setter on `_started` keeps a mere construction (or a test) from
  writing over the operator's saved scheme; `Start()` loads the file first, then applies.

## 2026-12-02 — Bracket pan/zoom: offsets are content units, and never swallow the mouse-down
## 2026-12-02 — Bracket pan/zoom: offsets are content units, and never swallow the mouse-down

**Context:** Added grab-and-drag panning and plain-wheel zoom to the bracket `ScrollViewer`s
(v0.45.1) via `Services/BracketPanZoom`, an attached behaviour shared by the Tournament tab and the
Display window. Four things worth remembering:

- **Scroll offsets are in *unscaled* content units, so zooming needs a ratio correction.** Because
  the zoom is a `LayoutTransform` (see the 2026-07-10 entry), the pointer's position inside the
  content is `(pointer + offset) / zoom`. Executing the zoom command changes `zoom` but leaves the
  offsets alone, which makes the view appear to fly towards the top-left. The behaviour reads the
  scale before and after and sets `offset' = (pointer + offset) * (zoom' / zoom) - pointer`, which
  keeps the box under the cursor fixed.
- **Force a layout pass before re-anchoring.** The ScrollViewer's extent (`ScrollableWidth`/
  `ScrollableHeight`) only updates on the next layout pass, and `ScrollTo*Offset` clamps against it -
  so re-anchoring straight after the command clamps to the *old* extent and lands in the wrong place
  at zoom-out. `viewer.UpdateLayout()` first, then scroll.
- **Don't set `e.Handled` on the pan's mouse-down.** Swallowing it also swallows the default
  focus-change, so a half-typed score in a `TextBox` (whose binding commits on lost focus) silently
  stayed uncommitted when the operator clicked the empty bracket. Capture the mouse instead; the
  drag works without touching the event.
- **Pan from the drag's *start* point, not per-move deltas,** so that scrolling into an edge (where
  the offset clamps) doesn't permanently eat the pointer's travel — otherwise dragging back the
  other way lags by however far it overshot. Also gate the whole gesture on
  `ScrollableWidth/Height > 0`, or a bracket that fits the window "pans" with no feedback at all.

## 2026-07-11 — Centre-out "bowtie" bracket layout: losers progresses leftward, so mind connector direction

**Context:** Reworked `BracketLayoutBuilder` (v0.34.1) so Double/Modified-Single Elimination put
round 1 in the middle, winners fanning right and losers fanning **left**. Two things to remember:

- **Connectors are direction-aware now.** The losers side lays its columns out from the centre
  outward to the left (`columnStep = -1`), which means a feeder sits to the *right* of the box it
  feeds. `AddConnector` takes a `leftward` flag: when true the elbow exits the feeder's **left** edge
  into the target's **right** edge (mirrored from the normal rightward elbow). Passing the wrong
  flag draws elbows that back-track across the box instead of between columns.
- **The losers-champion → Grand Final hand-off is routed under the bracket, not straight across.**
  In the bowtie the losers final is at the far left and the grand final at the far right, so a
  normal elbow between them would cross every winners box. `AddFeedbackLane` instead drops out the
  bottom of the losers final, runs one horizontal segment along a lane below *all* boxes
  (`laneY = max(box.Bottom) + LaneGap`), and rises into the grand final — which is why
  `PositionedMatchViewModel` grew `CenterX`/`Bottom` and `layout.Height` extends to the lane.
- **Centre column index = losers-round count.** Winners round 1 is placed at column
  `losers.Count`; the losers rounds occupy columns `0 … losers.Count-1` (LB Final leftmost, LB
  Round 1 adjacent to centre). Single Elimination has no losers, so the centre is column 0 and the
  whole thing degrades to the old left-to-right layout with zero special-casing.

## 2026-07-11 — Modified Single Elimination reworked into independent per-bracket qualifiers: watch the completion gate

**Context:** Reworked MSE (v0.34) so every group of 8 is its own bracket with its own winner (no
cross-pod stage). Two non-obvious traps:

- **`PropagateWinner` marked the whole tournament Completed the instant *any* terminal node
  finished.** That was fine when there was exactly one champion node (Single Elimination's final,
  or the old MSE cross-pod final), but with one terminal `Bracket Final` per pod, the first pod to
  finish would end the tournament while other pods were still playing. Fix: gate completion on
  `AllChampionNodesComplete` — *every* node with no onward winner feed (`FeedsIntoWinnerNodeId is
  null`, excluding Losers side) must have a completed match. This is only reached from
  `PropagateWinner`'s null-feed branch; Double Elimination decides completion in its own Grand-Final
  branch and never hits it, and any premature Completed set during bye-resolution is harmless because
  generation overwrites `Status = NotStarted` at the end.
- **A single 8-entrant pod's structure is byte-for-byte identical under the old and new code** (the
  old cross-pod "stage" over one pod's 2 reps *is* a single final match = the new Bracket Final), so
  the size-8 shape test and 13-match diagram test needed no changes. The divergence only appears at
  2+ pods. When updating the 16-entrant playthrough count: after fully playing pod 0 the match count
  is **17, not 13** — pod 0's own 13 plus pod 1's 4 round-1 matches, which materialize up front.

- **Valid-count rule:** `count ≥ 6 && 6·ceil(count/8) ≤ count`. The only invalid counts ≥ 6 are
  9, 10, 11 and 17 (a second/third bracket can't reach the 6 floor); everything from 18 up is valid
  because for `k ≥ 4` pods, `6k ≤ 8(k-1)+1`. 25 *is* valid (→ [7,6,6,6]).

## 2026-07-10 — A TextBlock with its own inline `<TextBlock.Style>` loses the implicit theme foreground and renders near-white on a light surface

**Issue:** The new Final Results column on the Tournament tab rendered the entrant-name text
near-white (invisible on the light card), while the place and payout columns beside it were fine.
The name TextBlock was the only one with an inline `<TextBlock.Style>` (added just to bold the
champion row via a `DataTrigger`), and — unlike the others — it had no local `Foreground`. Giving a
TextBlock its own `Style` (with no `BasedOn`) means it no longer picks up the implicit
`TargetType="TextBlock"` style in `Themes/Generic.xaml` that sets `Foreground` to
`TextPrimaryBrush`; with no local `Foreground` either, its color fell back to the inherited
`TextElement.Foreground`, which here was a light value — so the text washed out. (The Display
window's copy set `Foreground` explicitly and was unaffected.)

**Fix:** Put an explicit `Foreground="{DynamicResource TextPrimaryBrush}"` (a real local value, which
wins over everything) on that TextBlock. General lesson: any TextBlock that carries its own inline
`Style` — even one that only sets a trigger — should also set `Foreground` locally (or use `BasedOn`
the implicit style), or it silently drops the theme foreground. Same family of anonymous/implicit-
style foreground traps already documented for Button/TabItem headers in Generic.xaml.

## 2026-07-10 — Binding a Hyperlink's NavigateUri / a Run.Text to a get-only property throws "TwoWay binding cannot work on the read-only property"

**Issue:** The new About box (`AboutWindow`) binds a `<Hyperlink NavigateUri="{Binding
RepositoryUrl}">` with a child `<Run Text="{Binding RepositoryUrl}" />` to
`AboutInfo.RepositoryUrl`, a get-only (`=>`) property. At runtime, opening the window threw
"A TwoWay or OneWayToSource binding cannot work on the read-only property 'RepositoryUrl'..."
- caught by the global handler as an error dialog. Unlike `TextBlock.Text` (which defaults to
OneWay and bound fine for every other AboutInfo field), `Run.Text` binds **TwoWay by default**,
so it tried to write the displayed value back into a property with no setter and blew up.

**Fix:** Pin those bindings to `Mode=OneWay` explicitly (`{Binding RepositoryUrl, Mode=OneWay}`
on both the `NavigateUri` and the `Run.Text`). General lesson: for read-only (get-only) source
properties, `Run.Text` - and any target DP whose metadata sets `BindsTwoWayByDefault` - needs an
explicit `Mode=OneWay`, or WPF's default two-way write-back fails. When a bound value is display-
only against an immutable source, prefer stating `Mode=OneWay` rather than relying on the target's
default mode.

## 2026-07-10 — Clearing a tournament's owned entities in-place: dependents before principals, or EF throws "relationship... severed"

**Issue:** Rebuilding an edited tournament's content in place (`TournamentViewModel
.ClearTournamentContent`, for the new "Edit Tournament" -> "Save Settings" flow) needs to wipe
every child of the tournament - entrants, tables, matches, prize places, bracket+nodes, ring/chip
detail+entries - before regenerating them fresh. The first attempt cleared `tournament.Entrants`
first (mirroring the order fields are declared on the entity). Saving then threw: "The association
between entity types 'TournamentEntrant' and 'Match' has been severed, but the relationship is
either marked as required or is implicitly required... Consider using
'DbContextOptionsBuilder.EnableSensitiveDataLogging'..." - even though every `Match` was *also*
being marked deleted in the very same method, just a few lines later.

**Fix:** `Match.Player1EntrantId`/`Player2EntrantId` (and `RingLedgerEntry.EntrantId`,
`ChipGameEntry`'s winner/loser ids) are required (non-nullable) foreign keys to
`TournamentEntrant`. Calling `tournament.Entrants.Clear()` runs EF's navigation-fixup logic
immediately - as soon as an entrant is detached from the collection, EF checks whether anything
still references it via a required FK and, seeing `Match.Player1Entrant` still populated (from the
Include-heavy `GetByIdAsync` load) with the entrant not yet also marked deleted, throws right then
rather than waiting for the Match's own removal a few statements later. General lesson: when
clearing several related collections off one aggregate in one method, order the removals so every
*dependent* holding a required FK to another collection's rows (Match/LedgerEntry/ChipGameEntry ->
Entrant) is cleared *before* that referenced collection (Entrants) itself - the reverse order
throws even though everything ends up marked deleted in the same `SaveChangesAsync` batch.
`TournamentRepository.DeleteAsync` sidesteps this entirely by calling `_dbContext.Tournaments
.Remove(tournament)`, which walks the *whole* graph and marks everything deleted in one shot before
any fixup runs - that pattern only works when the whole aggregate is being deleted, not when
some children need to survive (the case here, since the `Tournament` row itself must stay).

## 2026-07-10 — Bracket zoom: a ScaleTransform inside a ScrollViewer needs LayoutTransform, not RenderTransform

**Issue:** Adding zoom to the bracket tree (a `Grid` sized to `Bracket.Width`/`Height`, hosting four
Canvas-panel `ItemsControl`s, inside a `ScrollViewer`) needed a scale factor applied to the whole
tree. `RenderTransform` is the more familiar/first-reached-for property for scaling an element, but
it applies purely at render time, *after* layout - the `ScrollViewer` measures/arranges its content
at the pre-transform size, so it never learns the content got bigger or smaller. At zoom > 100% that
means the scaled-up bracket clips against the viewport with no scrollbar to reach the overflow; at
zoom < 100% the `ScrollViewer` keeps reserving/allowing scroll range sized for the old (bigger)
extent.

**Fix:** Used `Grid.LayoutTransform` (a `ScaleTransform` bound to `ScaleX`/`ScaleY = BracketZoom`)
instead. `LayoutTransform` is applied *before* measure/arrange, so the `ScrollViewer` sees the
already-scaled size and computes correct scroll extents/scrollbar visibility at any zoom level.
General lesson for this codebase (and WPF generally): any scale/rotate transform on content that
lives inside a `ScrollViewer` (or any other layout-aware parent that needs to react to the
transformed size) must be a `LayoutTransform`, not a `RenderTransform` - `RenderTransform` is only
correct for purely cosmetic effects (e.g. a hover animation) that shouldn't perturb the parent's
layout at all.

## 2026-07-10 — Finishing a match froze the UI: an unnecessary full-graph reload after every result

**Issue:** Reporting a match result froze the app for several seconds. `TournamentViewModel
.FinishMatchAsync` called `await State.SelectTournamentAsync(tournament.Id)` after every save,
which re-runs `TournamentRepository.GetByIdAsync` - a query with `Include()` chained across six
largely-unrelated sibling collections (`Entrants`, `Tables`, `Matches` x3, `Bracket.Nodes`,
`RingGame.LedgerEntries`, `ChipGame.Entries`). EF Core compiles that into one SQL statement with
LEFT JOINs across all of them, so the row count roughly multiplies (entrants x matches x bracket
nodes x ...) instead of adding - a modest bracket returns many thousands of duplicated rows that
have to be transferred and de-duplicated client-side. Because Microsoft.Data.Sqlite has no true
async I/O, that whole query executed synchronously on the WPF Dispatcher thread, freezing the UI
for its full duration. The reload's only actual purpose (per the code comment removed in this fix)
was that `BracketGenerationService.RecordMatchResult` only sets `Player1EntrantId`/
`Player2EntrantId` on a newly-materialized advancing `Match`, not the `Player1Entrant`/
`Player2Entrant` navigation properties `MatchRowViewModel` reads player names from - so a reload
felt necessary to get those populated, when the `Ring Game`/`Chip Tournament` result-recording
commands already proved a full reload isn't needed (they just call `State.RebuildRounds()`
directly off the in-memory graph after saving).

**Fix:** In `FinishMatchAsync`, after `SaveChangesAsync()`, patch `Player1Entrant`/
`Player2Entrant` on each newly-materialized `Match` directly from `tournament.Entrants` (already
fully loaded in memory - see `TournamentStateService.RebuildRounds`'s own `entrantsById` comment),
then call `State.RebuildRounds()` instead of reloading. Also added `.AsSplitQuery()` to
`GetByIdAsync` itself so its remaining callers (opening/switching a tournament, deleting one)
don't pay the same cartesian-join cost - EF runs one SQL query per collection instead of one giant
JOIN, which is the right trade-off for a local SQLite file. General lesson for this codebase: any
`[RelayCommand]` that reloads the *entire* aggregate root just to refresh one or two navigation
properties should instead patch those properties in-memory from data already loaded on the
tracked graph - `GetByIdAsync`'s multi-collection `Include()` chain is expensive by construction
(it's designed for a cold load, not a per-action refresh) and this app already had the correct
in-memory-patch pattern living right next to the wrong one.

## 2026-07-09 — Chip Tournament table rotation: replay-from-scratch bug, and two documented simplifications

**Issue found while building `ChipGameService.ComputeTableBoard`:** the initial seeding step
filtered candidates with `entrants.Where(e => !e.IsEliminated)`. That looks right in isolation, but
`ComputeTableBoard` recomputes the *entire* board from scratch on every call, including the initial
seeding, using the entities' *current* `IsEliminated` flag - which `RecordGame` mutates permanently
as more games get replayed. So by the time a later `RecordGame` call recomputed the board to
validate itself, any player eliminated by an entry earlier in the same replay was already excluded
from the initial-seeding pass, scrambling the whole seat assignment (a walkthrough test caught this
immediately: an eliminated player's opponent ended up seeded at two tables at once, and requeued
losers vanished into a NextUp with impossible duplicates).

**Fix:** the initial-seeding filter should reflect "was this entrant still active *the moment
ShuffleAndSeatPlayers ran*", not "is this entrant currently eliminated" - those are the same thing
only until the first game gets replayed. `TournamentEntrant.SeedNumber` already captures that
moment (only assigned to entrants active at shuffle time), so the filter became
`e.SeedNumber is not null || !e.IsEliminated` - include anyone who was seeded (even if a later
replayed entry goes on to eliminate them; the entries loop removes them from their seat at the
right point) or who was never eliminated (a genuine late add with no SeedNumber, who falls to the
back of the queue via the existing "nulls last" ordering). General lesson: any "replay the whole
history from scratch" function must not read a mutable field that the replay itself (or a sibling
method) permanently updates as a side effect - it silently makes the function's output depend on
*how far* the history has already progressed, not just the history itself.

**Two documented simplifications, not bugs:**
- **Table order** is the trailing integer in `Table.Label` (regex, fallback ordinal string compare)
  since tables have no ordinal/CreatedAt column and are always machine-labelled "Table {n}" today,
  never renamed. Would need a real ordinal if a table-rename feature is ever added.
- **No anti-rematch rule.** When the NextUp queue is empty and only one player is free, filling a
  vacancy from the queue can immediately reseat that same player against the same opponent they just
  lost to (or, via consolidation, a fresh opponent - but not guaranteed distinct from recent history).
  Real pool-hall "winner stays" rotations have the same property when few players are left; fixing
  it would need tracking recent-opponent history per table, which wasn't asked for.

## 2026-07-08 — Modified Single Elimination byes: keep full-pod pairing, spread partial-pod byes, and mind the reps-stage round numbering

**Notes from adding even-split pods + byes to Modified Single Elimination (built on v0.22's bye
model):**

- **Don't change the full-pod round-1 pairing.** The original paired a pod's draw-order entrants
  (seed 1v2, 3v4, ...). A prize-payout test (`ModifiedSingleElimination_Size8_ThreeTiersOfTiedPodExits`)
  and others navigate a full pod by seed, so they encode that pairing. Switching full pods to the
  seed chart (1v8, 4v5, ...) broke them. Fix: only *partial* pods use the seed chart (to spread
  byes); a full pod keeps draw-order pairing. A full pod is a random draw either way, so this costs
  nothing and preserves every existing test.
- **Spread partial-pod byes via the 8-seed chart**, not draw order. Placing k entrants into the
  first k of 8 draw slots clusters the byes into an all-bye "phantom" round-1 match at the end;
  the seed chart puts byes on the high-seed slots so they spread one-per-match. Every pod is >= 4
  entrants (the even split guarantees it), so no round-1 match is ever all byes.
- **`BuildWinnersRounds2AndUp` must number rounds from its input round, not hardcode 2.** The reps
  stage (`BuildRepsStage`) sits *above* the pods' Final-side round 1, so its first built round is
  round 3+, not 2. Reading `round1[0].RoundNumber` keeps single elimination (input round 1 -> 2+)
  and the reps stage (input round 2 -> 3+) both correct.
- **Known nicety-gap:** the reps stage seeds reps by interleaved pod order into the standard chart.
  For power-of-two pod counts this keeps a pod's two reps apart until late (no regression), but for
  a few odd pod counts (e.g. 3, 7 pods) exactly one pod's two reps can meet in the first reps
  round. Not incorrect, just slightly early; documented rather than fixed.

## 2026-07-08 — Byes beyond round 1: a resolved-slot model, not a null-slot special case

**Issue:** Single Elimination handled byes by leaving a round-1 node's second slot null and
auto-completing it - but for round 2+ and the whole losers bracket, a null slot means "the feeder
hasn't been played yet", NOT "no one will ever arrive". Double Elimination with a non-power-of-2
field needs real byes in both brackets: a winners-bracket first-round bye produces no loser, so the
losers-bracket slot that loser would have filled must itself be a bye - and two such byes meeting
must collapse to nothing. A bare null slot can't express "permanent bye" vs "pending".

**Fix:** Added `Slot1IsBye`/`Slot2IsBye` to `BracketNode` (migration `AddBracketNodeSlotByes`). A
slot is *resolved* once it holds an entrant OR is a bye (`SlotXResolved`). One resolution method,
`AdvanceInto`, handles every case when a slot is set: two entrants -> Scheduled match; one real
entrant against a bye -> a Completed bye that advances the entrant; two byes -> a phantom that hosts
no match but propagates a bye forward via `PropagateWinnerBye`. Generation pads to the next power of two and,
in a post-build pass, advances each winners round-1 bye and calls `PropagateLoserBye` to seed the
losers bracket with byes; the cascade is automatic. Key correctness points learned:

- The propagation helpers had to change from returning a single `Match?` to `List<Match>`, because
  one real result can now cascade through several byes and materialize multiple matches at once -
  all must be returned so `RecordMatchResult`'s caller can `TrackNew` each.
- A node must NOT auto-complete while any slot is unresolved (neither entrant nor bye) - otherwise
  a round-2 node with one arrived player would wrongly bye them through. `AdvanceInto` guards on
  `Slot1Resolved && Slot2Resolved`.
- Persisting the bye flags (vs resolving byes only at generation) is required because a
  losers-bracket bye slot pairs with a *pending* real feeder whose loser isn't known until a match
  is played at runtime; the bye flag has to survive to that moment for the auto-advance to fire.

## 2026-07-08 — Deleting a tournament: let EF cascade the tracked graph; don't rely on a raw single DELETE

**Issue:** Adding "delete a tournament" needed to remove the tournament plus its entrants, tables,
matches, bracket detail + nodes, prize places, and ring/chip detail rows. All of those child tables
have an `ON DELETE CASCADE` FK back to `Tournaments`, so a naive `DELETE FROM Tournaments WHERE
Id=?` looks like it should just work with `PRAGMA foreign_keys=ON`. It doesn't reliably: the graph
also has *internal* `Restrict` FKs - `Match.Player1/2EntrantId → TournamentEntrants`, `Match.TableId
→ Tables`, `BracketNode.MatchId → Matches`. During a DB-driven cascade SQLite deletes the top-level
children in an unspecified order, so it can try to delete a `TournamentEntrant` (or `Table`, or
`Match`) while a row that `Restrict`-references it still exists → `FOREIGN KEY constraint failed`.

**Fix:** `TournamentRepository.DeleteAsync` loads the full owned graph via `GetByIdAsync` (so every
child is change-tracked) and then `_dbContext.Tournaments.Remove(tournament)` + `SaveChangesAsync`.
EF computes the correct topological delete order for the tracked graph (bracket nodes before
matches, matches before entrants/tables, etc.), so the internal Restrict FKs are satisfied. It also
detaches the deleted entities from the singleton `DbContext` afterward (unlike `ExecuteDelete`,
which bypasses the tracker and would leave stale tracked instances behind). Note the earlier
`TrackRemoved` warning about `Remove()` throwing a duplicate-identity error applies to removing a
*detached* entity reachable by multiple include paths - removing the still-attached, fully-tracked
aggregate root is fine, and a real-SQLite test (`TournamentDeletionTests`) confirms a full
single-elimination tournament deletes cleanly with its players left intact.

## 2026-07-08 — "Create Tournament does nothing": the button worked, but its StatusMessage had nowhere to display on the Tournament Settings tab

**Issue:** User reported the Create Tournament button "seems to not function." The button was fine -
`CreateTournamentCommand` is a plain `[RelayCommand]` (always enabled) that runs and, on any
validation failure (e.g. a non-power-of-2 Double Elimination entrant count, <2 entrants, prize
percentages ≠ 100%), returns early after setting `StatusMessage`. The real problem: the Tournament
Settings tab had **no element bound to `StatusMessage`**. The Players/Teams/Tournament tabs each
show it, but when the create/configure form was split onto its own tab back in v0.15.1, the status
line didn't come with it. So every rejected create set a message that rendered nowhere - the click
looked like a no-op, and even a *successful* create gave no on-tab confirmation.

**Fix:** Added a `TextBlock` bound to `StatusMessage` directly beneath the Create Tournament button
(inside the form's `StackPanel`, not at the bottom of the tab - a first attempt put it in a bottom
`Auto` row of the outer grid, but the `*`-height form row pushed it to the very bottom of the tall
tab, far from where the user clicks). Uses `NonEmptyToVisibilityConverter` so it only appears when
there's a message. General lesson: when moving a command's trigger to a new view, move (or
re-add) its feedback surface too - a `StatusMessage`-style property is invisible unless some
element in the *current* view binds it, and WPF won't warn you that nothing does.

## 2026-07-08 — Driving the app with synthetic mouse clicks: make the PowerShell process DPI-aware and pin the window first

**Issue:** Verifying the v0.19 modal editors meant clicking real buttons (the New/Edit/Delete
toolbar lives inside the `TabControl`, so UI Automation can't see it — see the older TabControl
note below — leaving coordinate-based clicks as the only option). Two things made the first several
click attempts land in the wrong place or on the wrong window: (1) this machine runs at a display
scale (~150%), so a screenshot captured via `Graphics.CopyFromScreen` is in *physical* pixels while
`SetCursorPos` in a non-DPI-aware process uses *logical* pixels — the two coordinate spaces differ
by the scale factor (here ~1.57×), so a cursor sent to "where the button is in the screenshot"
misses. (2) `ShowWindow(h, SW_RESTORE)` and foreground-stealing by other windows kept moving/
resizing the app between capturing and clicking, and multi-monitor virtual-screen offsets made
absolute coordinates unstable.

**Fix:** Every PowerShell tool call that captures or clicks calls `SetProcessDPIAware()` **first**
(before any GDI/cursor call) so capture and cursor share the physical-pixel space; the window is
pinned once — restored, moved to a known rect, the rect read back, kept topmost — and click
coordinates come straight off a 1:1 capture of that same rect. For a native modal (MessageBox) that
isn't the pinned window, capture the full virtual screen and scale the displayed-image coordinates
by the physical/displayed ratio shown in the image note. This got New Player → validate → save →
confirm-delete clicking reliably. General lesson: for this app, coordinate clicks are fine but only
after DPI-awareness + a one-time window pin; re-`ShowWindow`-ing every step just moves the target.

All of that now lives in `.claude/skills/run-app/scripts/Pin-AppWindow.ps1` (`Pin-AppWindow`,
`Save-AppWindowScreenshot`, `Invoke-AppClick`), so a check calls the helpers instead of writing the
`Add-Type`, `SetCursorPos`/`mouse_event` and `CopyFromScreen` calls itself.

**Instructions (do this every time you drive the app with clicks/screenshots):**

Dot-source the script in every call that captures or clicks and use its three helpers; the script
holds the DPI call, the one `Add-Type`, and the cursor/capture code, so a check has none of its own:

```powershell
. "<repo>\.claude\skills\run-app\scripts\Pin-AppWindow.ps1"
$main = Pin-AppWindow -Title 'Pool Tournament Manager' -Width 1200 -Height 700
Save-AppWindowScreenshot $main 'screenshots\.tmp-check\main-before.png'   # 1:1, physical pixels
Invoke-AppClick $main 198 114                                             # pixel read off that image
```

1. `Pin-AppWindow` restores the window, moves it, reads `GetWindowRect` back, throws if the pin did
   not take, and waits about a second before returning so the batch's first click is routed — pin
   once per window and do NOT re-`ShowWindow`/restore on later steps.
2. `Save-AppWindowScreenshot` captures the pinned rect at 1:1 in physical pixels (the dot-source made
   the process DPI-aware), creates the target folder, and throws if the window moved or resized since
   the pin.
3. `Invoke-AppClick` takes the pinned object plus a pixel from that image and clicks at
   `Left + x, Top + y`; it throws if the point is outside the window, which catches a screen
   coordinate or a point measured on the other window.
4. Keep the window topmost through the click — the pin sets it; don't switch to HWND_NOTOPMOST
   between capture and click.
5. For a native modal (MessageBox) not covered by a pinned rect, capture the full virtual
   screen and scale displayed-image coordinates by the physical/displayed ratio — the helpers only
   cover a pinned window.
6. Remember TabControl tab-page content is invisible to UI Automation, so coordinate clicks are
   the only path for on-tab controls — which is why steps 1–4 are mandatory, not optional.

This is also recorded as a standing rule in CLAUDE.md ("Manual UI Testing (DPI awareness)").

### 2026-12-04 — addendum: pick the window by title, and check the `MoveWindow` actually took

A check of the Display window's round schedule strip lost two rounds of clicking to the *window
handle* rather than the coordinates, so both traps are worth knowing before the next UI check:

- **`MainWindowHandle` is not "the main window".** `(Get-Process PoolTournamentManager.App)
  .MainWindowHandle` (and `Process.MainWindowHandle`) answers with the process's first top-level
  window in Z-order that is visible and unowned — and the Display window is exactly that: a
  separate, unowned top-level window. Once the Display is open the property can hand back the
  *Display*, so a script that "pins the main window" moved and measured the second screen instead.
  Pinning worked before the Display existed and broke only once it was open, which is what made it
  look like a coordinate problem. Find each window explicitly with `EnumWindows` +
  `GetWindowText` on an exact title match — `"Pool Tournament Manager"` for the main window and
  `"Pool Tournament Manager - Display"` for the second screen — and keep both handles for the rest
  of the batch.
- **`MoveWindow` can return without moving anything, and only a `ShowWindow(SW_RESTORE)` first
  makes it take.** Against a window that was still maximized/settled from its own show sequence,
  `MoveWindow(h, x, y, w, h, true)` came back looking successful while `GetWindowRect` still read
  the old rect, so every click computed from the intended pin was off by the un-moved position.
  The sequence that actually moved it: `ShowWindow(h, 9)` (`SW_RESTORE`) *once*, then
  `SetWindowPos(h, HWND_TOPMOST, x, y, w, h, SWP_NOZORDER)`; read the rect back to confirm before
  clicking. (Still don't re-`ShowWindow` between steps — the restore belongs to the one-time pin,
  not to each click. `Pin-AppWindow` is exactly this sequence.)

General lesson: when a click lands somewhere unrelated and the coordinates were read off a fresh
screenshot, suspect the window identity and its real rect before the arithmetic. Log the title and
`GetWindowRect` of the handle the script is about to move — that pair identified both of these in
one pass, while `WindowFromPoint` returned the desktop's `SysListView32` and UI Automation's
`FromPoint` only ever reported the `TabControl`.

### 2026-12-04 — addendum 2: the first click right after the pin can be swallowed

Pinning the freshly launched main window with `Pin-AppWindow` and clicking the Tournament tab in
the same breath lost that click: the pin had taken exactly (`GetWindowRect` read
`26,26 1200x700`), but the app stayed on the Players tab, so the click meant for "Open Display
Window" landed on an unrelated control and the Display never opened. The check ended in a retry
that pinned the same already-running window and waited before clicking.

Nothing was wrong with the title lookup or the pin, only the timing: the first synthetic click
after a restore or relaunch can arrive before the window is ready to route it. The fix went into the
helper rather than into each check — `Pin-AppWindow` now sleeps about a second once `GetWindowRect`
has confirmed the rect and before it returns, so a click straight after the pin lands (re-verified
live: pin, immediate click on the Tournament tab, Display opened). Only a hand-rolled pin still
needs that pause of its own. Where a click is meant to change what is on screen, confirm the change
rather than assuming it landed.

### 2026-12-04 — addendum 3: the pin passed `SWP_NOZORDER` with `HWND_TOPMOST`, so it never set topmost

`Pin-AppWindow` moved the window with `SetWindowPos(h, HWND_TOPMOST, x, y, w, h, SWP_NOZORDER)`.
`SWP_NOZORDER` tells Windows to ignore the `insertAfter` argument — and `HWND_TOPMOST` is passed *in*
that argument — so the topmost half of the call was silently discarded. The pin still looked right in
the checks because a freshly launched window is in front anyway; against another app claiming the
foreground, a click at the pinned coordinates could have landed on it instead.

The fix drops the flag (`flags = 0`) and then verifies the result: `GetWindowLong(h, GWL_EXSTYLE)`
must include `WS_EX_TOPMOST`, or the pin throws (live: `exstyle=0x40108`, topmost set).
`Invoke-AppClick` grew the matching guard — `WindowFromPoint` at the click point, then
`GetWindowThreadProcessId` — and refuses to press when the window there belongs to another process
(restoring the cursor first), which still allows the app's own popups and the Display while
refusing a browser or mail window. `Wait-AppWindow` (timeout, returns handle/title) replaced the
`do { Start-Sleep; Get-AppWindowTitle } while` loops checks used to paste.

General lesson: a `SetWindowPos` flag that says "ignore that argument" really does ignore it —
verify the z-order you asked for the same way the rect is verified, and treat "nothing happened"
as the default until a read-back says otherwise.

## 2026-07-08 — `ComboBox.SelectedItem` bound to a ViewModel property silently goes null when its `ItemsSource` collection is cleared/rebuilt

**Issue:** Added Division/Location filter drop-downs to the Tournament Settings tab, backed by
`AvailableDivisionFilters`/`AvailableLocationFilters` (`ObservableCollection<string>` rebuilt from
scratch - `.Clear()` then re-`.Add()` - every time `LoadTeamCandidatesAsync` runs), with each
ComboBox's `SelectedItem` two-way bound directly to a `TeamDivisionFilter`/`TeamLocationFilter`
string property defaulting to a `"(All)"` sentinel. Worked in an isolated unit test (no real
ComboBox involved) but in the running app the Teams checklist came up completely empty and the
drop-downs looked unselected/blank. Root cause: `ObservableCollection.Clear()` raises a
`NotifyCollectionChangedAction.Reset` event; WPF's `Selector` (ComboBox's base) responds to a
Reset on its `ItemsSource` by clearing its own selection, pushing `SelectedItem = null` back
through the two-way binding - so the property was reset to `null` mid-reload, before the list was
even repopulated. Since `null != "(All)"`, the filter predicate then treated every team as
not-matching-the-selected-division and excluded all of them, indefinitely, since nothing tells a
ComboBox to re-select a value once its `ItemsSource` is populated again.

**Fix:** After rebuilding both filter-option lists in `LoadTeamCandidatesAsync`, explicitly
re-assign `TeamDivisionFilter = AllFilterOption` and `TeamLocationFilter = AllFilterOption`.
General lesson: any property two-way bound to a `Selector.SelectedItem` (ComboBox/ListBox/etc.)
whose `ItemsSource` collection gets cleared and rebuilt must have its value explicitly
re-asserted afterward - don't assume the old value survives the round trip, and don't trust a
passing unit test that never exercises a real `Selector` to catch this class of bug; verify
collection-backed ComboBox filters manually in the running app.

## 2026-07-08 — A merged `ResourceDictionary` file can't `StaticResource` a key its parent declares

**Issue:** Adding a rating column to `Themes/BracketTemplates.xaml`'s `PlayerLineTemplate` needed
to hide it with `Visibility="{Binding HasRating, Converter={StaticResource BoolToVisibilityConverter}}"`.
`BoolToVisibilityConverter` is declared directly in `App.xaml`'s own `<Application.Resources>`,
which merges in `BracketTemplates.xaml` via `<ResourceDictionary Source="..."/>`. That merge only
goes one direction: the parent (`App.xaml`) can see everything in the child dictionary it merges
in, but the child dictionary's own XAML has no visibility into keys declared by whichever parent
happens to merge it in - `StaticResource` lookup for content authored inside `BracketTemplates.xaml`
only searches that file's own resources (and anything *it* merges in), so the key doesn't resolve.

**Fix:** Declare a second `<BooleanToVisibilityConverter x:Key="BoolToVisibilityConverter" />`
directly inside `BracketTemplates.xaml` itself. Duplicate keys across separate dictionaries don't
conflict - each dictionary resolves its own `StaticResource`s from its own scope first, so this
file's `DataTemplate`s find the local copy while the rest of the app keeps using App.xaml's.
General lesson: any shared/reusable `ResourceDictionary` file that references a converter/brush
also used app-wide should declare that resource locally (or merge it in explicitly), never assume
a `StaticResource` will find something declared only by whatever parent dictionary happens to
include the file.

## 2026-07-08 — TabItem: `ContentTemplate` Setter silently replaces the tab PAGE content, not the header text

**Issue:** Restyling `TabItem` in `Themes/Generic.xaml` to look like a button needed the header's
plain-string `Content` to get a real local `Foreground` (same trap as Button's `ContentTemplate` -
see the 2026-07-06 entry below and NOTES.md's precedence traps generally). The header is presented
inside the `TabItem`'s `ControlTemplate` via `<ContentPresenter ContentSource="Header" .../>`. Per
WPF's `ContentSource` convention, that specific `ContentPresenter` reads `HeaderTemplate` (and
`HeaderTemplateSelector`/`HeaderStringFormat`), NOT `ContentTemplate` - `ContentTemplate` is a
completely different property, still governing the TabItem's own `Content` (the tab *page*).
Setting a `Style` `Setter Property="ContentTemplate"` on `TabItem` therefore did nothing to the
header, and instead got picked up by `TabControl`'s own template (`<ContentPresenter
ContentSource="SelectedContent" />`), which auto-binds `ContentTemplate` to the *selected* TabItem's
`ContentTemplate`. The result: every tab page's real content (a `ScrollViewer` wrapping the actual
UI) got replaced by the new `DataTemplate`'s `TextBlock Text="{Binding}"` - which rendered as the
literal `ToString()` of whatever object `{Binding}` resolved to, e.g. "System.Windows.Controls.
ScrollViewer" - visible on every tab, not just the one being restyled, since the Style applies to
all `TabItem`s.

**Fix:** Use `Setter Property="HeaderTemplate"` instead of `ContentTemplate` on the `TabItem`
`Style`. General lesson: whenever a `ControlTemplate` presents a sub-part via
`ContentSource="X"`, any Style Setter meant to affect that sub-part must target `XTemplate`/
`XTemplateSelector`/`XStringFormat`, not the plain `Content`/`ContentTemplate` properties - those
remain wired to the control's own (different) `Content` property and can silently leak into
whatever else reads it (here, the parent `TabControl`'s `SelectedContentTemplate`).

## 2026-07-07 — Elimination-bracket prize payouts beyond 1st/2nd are a deliberate approximation, not exact placement

**Issue:** Building `PrizePayoutService` for the new entry-fee/prize-payout feature needs a
"finishing place" for every entrant. Round Robin and Chip Tournament already compute one exactly
(a full strict order / an elimination-sequence number - see `RoundRobinStandingsService`/
`ChipGameService.ComputeStandings`). Elimination brackets (Single/Double/Modified) have **no such
concept anywhere in the codebase** beyond the champion (the final's winner) - grepping for
"RunnerUp"/"Placement" turns up nothing. A bracket only ever *decides* a strict order for 1st and
2nd; every earlier round eliminates multiple entrants with no inherent ranking between them (e.g.
both semifinal losers are simply "eliminated in the semifinals"). Building exact bracket-depth
placement would require bespoke graph traversal per `BracketKind` - and, for Modified Single
Elimination specifically, per-pod traversal too, since pod-eliminated entrants never enter the
shared Final-side bracket at all - with no existing precedent to build on.

**Fix (a scope decision, not a bug fix):** 1st/2nd are computed exactly (find the deciding match
per `BracketKind` - the top Winners/Final-side node, or the Grand Final preferring its reset match
if one was played). Everyone else is ranked by match win/loss record (wins desc, losses asc, name),
**excluding bye matches** from the count so a round-1 bye doesn't inflate one semifinalist's win
count relative to another who played every round. Entrants with an identical record tie and split
the combined payout for the place range they occupy evenly. This is a defensible, well-tested
approximation (see `PrizePayoutServiceTests` - it produces exact results for every case that has
one, e.g. Double Elimination's N=4 bracket has zero ties since each round eliminates exactly one
person), but it is *not* the same thing as true bracket-depth seeding placement. Anyone tempted to
"fix" a payout split that looks slightly off for a large/irregular bracket should know this is
working as designed, not a latent bug - see PROGRESS.md's Next Steps for the same call-out.

## 2026-07-07 — Modified Single Elimination: two bugs, one from a test, one only visible in the UI

**Issue 1:** `BracketGenerationService.GenerateModifiedSingleElimination` feeds every pod's 2
"Final Four" winners into a shared cross-pod single-elimination stage via the existing
`BuildWinnersRounds2AndUp` helper. That helper's target-slot inference falls back to the
*completed* node's own `PositionInRound % 2` when no explicit `FeedsIntoWinnerSlot` is set - a
convention that's only unambiguous when the round being fed from was built with clean, freshly
assigned 0-based positions (true for every other caller of this helper). The interleaved
cross-pod list instead carries each node's *pod-relative* `PositionInRound` (e.g. two different
pods' "lane 0" rep can both be even), so two reps from different pods could both resolve to slot
1, and slot 2 of the target semifinal node never got filled - it silently never materialized. A
16-entrant playthrough test (`PlayThrough16Entrants_...`) caught this immediately as a match-count
assertion off by exactly 2 (the missing semifinal matches); an 8-entrant (single-pod) test could
never have caught it, since a single pod's 2 reps happen to fall on parity-compatible positions by
coincidence.

**Fix:** After wiring the cross-pod rounds, explicitly set
`interleaved[i].FeedsIntoWinnerSlot = i % 2 == 0 ? 1 : 2` from the interleaved list's own index,
overriding the ambiguous parity fallback. General lesson: `BracketNode`'s own doc comment already
warns that the slot-parity fallback requires both inputs to arrive via "the same path" with
naturally alternating positions - any time a round is built by merging nodes from otherwise
independent numbering schemes (not just double elimination's winner/loser merge), assume the
fallback is wrong and set the slot explicitly.

**Issue 2:** After the generator was fully correct (and covered by 82 passing Core tests), the
bracket still didn't render at all when creating a Modified Single Elimination tournament in the
real app - `TournamentViewModel.RebuildBracket()` and `DisplayWindowViewModel`'s equivalent both
compute `IsEliminationBracket` from a hardcoded `format is TournamentFormat.SingleElimination or
TournamentFormat.DoubleElimination` check that predates this format and was never extended, so the
new format's `Bracket` was always built as empty. No Core test could have caught this - the bug is
entirely in App-project format-eligibility lists that mirror each other without a shared source of
truth. Fix: added `or TournamentFormat.ModifiedSingleElimination` to both. General lesson: grep for
every `TournamentFormat.SingleElimination or TournamentFormat.DoubleElimination`-shaped check
across the App project (not just Core) whenever a bracket-based format is added - Core's tests
cover generation/wiring correctness but nothing exercises the UI's own parallel "which formats
show a bracket" lists.

## 2026-07-07 — Singleton `TournamentStateService` + Scoped `ITournamentRepository` silently split the DbContext in two

**Issue:** Finishing a match showed "Result recorded" - score frozen, winner bolded, bracket
advanced, duration displayed - but a full app restart reverted the match to unplayed. The DB was
never actually written to for any *mutation* of an existing entity (score/status/winner on a
`Match`, `Slot2EntrantId`/`MatchId` on a `BracketNode`); brand-new inserts (`TrackNew`) DID persist,
which is what made the bug so confusing - the visible "half-success" (new bracket-advancement Match
row present, but disconnected from its BracketNode, and the original match still `Scheduled`) came
from two different `PoolTournamentDbContext` instances being in play. `TournamentStateService` is
`AddSingleton`; `ITournamentRepository`/`PoolTournamentDbContext` were `AddScoped`. A Singleton that
depends on a Scoped service is a classic DI "captive dependency": .NET's container resolves the
Singleton's own dependencies through the *root* container cache (not the ambient scope), so
`TournamentStateService`'s `ITournamentRepository` ends up as a materially different instance than
the one resolved directly for `TournamentViewModel`'s own constructor parameter - even though both
are (in this app) ultimately requested from the same single `_appScope`. `GetByIdAsync` (via State)
loaded and tracked the Tournament graph in context A; `SaveChangesAsync()` (via the ViewModel's own
field) ran against context B, which had never seen that graph, so mutating an already-tracked
`Match`/`BracketNode` there was a silent no-op - confirmed by dumping
`_dbContext.ChangeTracker.Entries().Count()` at both call sites (33 vs. 8) and the constructor's
`Environment.StackTrace` (one resolution path went through `VisitScopeCache`, the other through
`VisitRootCache`). This bug predates this session's changes - it would have silently dropped every
`ReportResultAsync` call past the tournament's own creation-time save, for the entire life of the
app; it just took a session that actually restarted the app and diffed before/after to notice, since
the in-memory ViewModel state looks identical either way.

**Fix:** Registered `PoolTournamentDbContext`, `ITournamentRepository`, and `IPlayerRepository` as
`Singleton` instead of `Scoped` in `App.xaml.cs` (`AddDbContext(..., contextLifetime:
ServiceLifetime.Singleton, optionsLifetime: ServiceLifetime.Singleton)`). This app only ever creates
one `IServiceScope` (`_appScope`, for its whole process lifetime), so Scoped was never buying
anything - Singleton just makes the existing one-context-for-the-app-lifetime assumption explicit
and removes the captive-dependency split. General lesson: a Singleton that takes a Scoped
constructor parameter is a bug waiting to happen even when `ServiceProvider.CreateScope()` is only
called once - verify by comparing `dbContext.GetHashCode()`/`ChangeTracker.Entries().Count()` at
the read site vs. the write site if a save silently doesn't stick. A full app **restart** (not just
navigating away and back in the running app - that reuses the same tracked, still-correct-looking
in-memory objects) is the only way this class of bug reliably surfaces.

## 2026-07-07 — `DbContext.Remove()`'s navigation-graph cascade threw a duplicate-tracked-entity error

**Issue:** Regenerating a bracket after adding a player (`TournamentViewModel.RegenerateBracket`)
needs to discard the old `Match`/`BracketNode`/`BracketDetail` rows before creating new ones. Doing
that via `_dbContext.Remove(entity)` (mirroring `TrackNew`'s `_dbContext.Add(entity)`) threw "The
instance of entity type 'Match'/'Player'/'BracketNode' cannot be tracked because another instance
with the same key value ... is already being tracked" on the second or later `Remove()` call in the
same batch. Unlike `Add()` (which only needs to succeed once per entity), `Remove()` walks the
*entire* reachable navigation graph from the given entity (e.g. `Match.Player1Entrant.Player`) to
cascade the delete - and `TournamentRepository.GetByIdAsync`'s Include chain reaches the same
Match/TournamentEntrant/Player rows via more than one path (`Matches` directly, and via
`Bracket.Nodes.Match`), so that graph walk re-attaches an already-tracked entity through a second
path and trips the identity-map conflict.

**Fix:** Use `_dbContext.Entry(entity).State = EntityState.Deleted` instead of `Remove()` in
`TrackRemoved` - it marks only the given entity as Deleted without touching its navigation graph.
General lesson: `Add()`/`Remove()` are graph-walking convenience APIs; anything that repeatedly
mutates an already-fully-loaded aggregate (not a fresh, just-queried root) should prefer the
single-entity `Entry(...).State = ...` form to avoid this whole class of "already tracked via a
different path" error.

## 2026-07-06 — Verified a WPF window's look by rendering it to PNG from a tiny harness, not by driving the live app

**Issue:** The v0.8 bracket-tree Display redesign is a purely visual feature - the only way to
know it's right is to *see* it. Driving the real app to get there (create tournament, add
players, generate bracket, select it, open the Display window) means many coordinate clicks
through the exact surface this app is hostile to (UI Automation can't see tab-page content;
synthetic "Report Result" clicks no-op/race - both documented below), and the app also starts
with an empty DB and no auto-selected tournament.

**Fix:** Two throwaway console projects in the scratchpad (not added to the solution):
(1) a **seeder** that `ProjectReference`s Core+Data and builds a real 8-player single- and
double-elimination tournament through the actual services (`SeedingService`,
`BracketGenerationService`, `TournamentRepository`) into a scratch copy of the app's SQLite DB,
playing out all but the final matches; (2) a **render harness** (`WinExe`, `UseWPF`,
`ProjectReference`s the App) that creates its own `Application`, merges the App assembly's theme
dictionaries via `pack://application:,,,/PoolTournamentManager.App;component/Themes/...`, defines
the same converter resource keys App.xaml does, loads the seeded tournament through a real
`TournamentStateService`, constructs the **real** `DisplayWindow` + `DisplayWindowViewModel`
(+ a `new ThemeService()`), and on `ContentRendered` captures the window with
`RenderTargetBitmap` to a PNG, then `Shutdown()`s. This renders the true XAML + palette with zero
clicks and is deterministic. General lesson for this codebase: to verify how a WPF window *looks*,
render it to a bitmap from a harness that reuses the real window/VM/themes - it sidesteps every
UI-automation and synthetic-click trap and is repeatable. (Back up the dev DB's `.db`+`-wal`+`-shm`
before seeding and restore after, so the user's environment is left as it was.)

## 2026-07-06 — The .NET SDK vanished (only the runtime remained), blocking every build

**Issue:** At the start of the v0.7 work, `dotnet build`/`test`/`ef`/`run` all failed with "No
.NET SDKs were found" even though prior sessions built fine. `C:\Program Files\dotnet` still had
`dotnet.exe`, `host`, and `shared` (the runtimes: NETCore.App and WindowsDesktop.App 8.0.28 and
10.0.9) but no `sdk` folder at all - so only the runtime host was present, not the SDK. Something
(a Windows/VS update, most likely) had removed the SDK.

**Fix:** Reinstalled the SDK the project targets with `winget install --id Microsoft.DotNet.SDK.8
-e` (landed 8.0.422), then `dotnet tool install --global dotnet-ef`. Builds/tests/migrations
worked immediately after. Note for a future session: if `dotnet` is on PATH but reports no SDKs,
check for the `sdk` subfolder before assuming a PATH problem - the runtime and SDK are installed
(and can be removed) independently. Also, on this machine the `dotnet` on the Git Bash PATH
doesn't resolve; run .NET commands from PowerShell (or via the full path
`C:\Program Files\dotnet\dotnet.exe`).

## 2026-07-06 — Verified ring game via a real-SQLite integration test instead of UI automation

**Issue:** v0.7 (ring game) needed end-to-end verification, but this app's UI is hostile to
automation: `AutomationElement` can't see tab-page content at all, and synthetic clicks are
unreliable (both documented below). Driving a brand-new multi-step money flow that way would have
been slow and low-confidence.

**Fix:** Verified the risky App->Data seam with a headless integration test in
`PoolTournamentManager.Data.Tests` that drives the exact patterns the ViewModel uses against a
real SQLite file - `AddAsync` on an untracked root at creation, then `TrackNew` for each
mid-aggregate insert (money-ball payout, cash-out marker), reloading through the eager-loading
`GetByIdAsync` after every step so nothing passes on change-tracker memory alone. The app was
still launched once to confirm it starts and renders (migration applies, XAML parses, DI
resolves). General lesson: for this codebase, an integration test through the repository is a
better verification of a persistence change than fighting the UI-automation limitations - and it
stays as a regression guard. `Core` logic stays in `Core.Tests`; the persistence round-trip goes
in `Data.Tests`.

## 2026-07-06 — "Report Result" button's first click after typing scores does nothing; a second click always works

**Issue:** Driving the app via synthetic mouse clicks (SetCursorPos + mouse_event) to verify round
robin end-to-end, clicking "Report Result" immediately after typing both scores routinely produced
no effect at all - no status message change, no standings update, button stayed enabled - on the
*first* click. A second click on the exact same spot, with no other change, then worked every
single time. Not fully root-caused (candidates: the TextBox's `PropertyChanged`-triggered binding
update racing the click's mouse-down, or the button needing a prior `MouseEnter` to arm its
click handling that a synthetic click skips) - flagged here rather than fixed, since it never
reproduced with a genuine slower human click pattern (deliberate pauses between typing and
clicking) and this may be purely an artifact of synthetic-input timing, not a real defect.

**Related false alarm:** the same double-click habit (retrying a click immediately after one that
*looked* like a no-op) once produced a real-looking `SQLite Error 19: FOREIGN KEY constraint
failed` crash on `SaveChangesAsync` during a round-robin "Report Result" call. Replaying the exact
same tournament-creation-then-report sequence twice more - once against a fresh empty database,
once against a copy of the actual crashed session's database (including its `-wal`/`-shm`
sidecar files, which SQLite needs alongside the main `.db` file to see the most recent committed
writes - a plain copy of just the `.db` file will look stale) - never reproduced the crash. Most
likely explanation: the first "no-op" click had actually already started its async save, and the
too-fast retry raced a second `SaveChangesAsync` on the same non-thread-safe `DbContext` instance.
`[RelayCommand]`-generated commands in this codebase don't guard against concurrent execution
anywhere (not just this one) - worth a real fix (e.g. disabling the button while its command runs)
if this ever surfaces from a genuine double-click, but not chased further here since a single
click always works correctly and no data corruption occurred.

## 2026-07-06 — System.Text.Json silently dropped a hand-written enum string, falling back to the default

**Issue:** Manually wrote `{"ColorScheme":"Red"}` into `settings.json` to test the load path before
trusting UI automation to click the right button (UI automation was proving flaky in this
environment - see below). The app loaded and showed Green (the fallback default) instead of Red,
with no visible error. Root cause: `System.Text.Json` serializes enums as their underlying
**integer** by default; deserializing a **string** ("Red") into that same enum property throws
`JsonException`, which `AppSettingsStore.LoadColorScheme`'s catch-all correctly swallowed (by
design - a corrupt settings file should never block startup) but which also masked this bug
completely, since the fallback (Green) looks identical to a legitimate first-run default.

**Fix:** Added `JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } }`, applied
to both `Serialize` and `Deserialize`, so the persisted file actually stores (and accepts) the
enum's name. General lesson for this codebase: a silent fallback that exists to protect against a
corrupt file also hides genuine serialization mismatches - when a persisted setting doesn't seem
to be loading, check the fallback path is even being hit before assuming the bug is elsewhere (a
one-line temporary `throw` instead of `catch` would have surfaced this immediately).

## 2026-07-06 — UI Automation couldn't see a TabControl's selected page content at all

**Issue:** After retemplating `TabControl` (see the entry below from the previous session) to
separate the tab strip's background from the content area's, `AutomationElement.FindAll` for
*anything* inside the selected tab's page - buttons, text, all of it - returned zero results,
even though the content rendered correctly on screen and was interactable by mouse/keyboard. Not
fully root-caused given the time available; suspect the custom template's plain
`ContentPresenter ContentSource="SelectedContent"` inside a `Border` doesn't get hooked into
`TabControlAutomationPeer`'s expectations the same way the default template's does.

**Fix:** Not fixed - noted here so a future automated-UI-testing attempt against this app knows to
expect it, and knows the content is real (confirmed via screenshots) even when automation can't
see it. Verification for this session fell back to mouse clicks (once a coordinate-calculation
mistake was found and corrected) and direct manipulation of the persisted settings file instead.

## 2026-07-06 — Window's own native title bar isn't reachable from WPF at all

**Issue:** Wanted the OS-drawn title bar (with the minimize/maximize/close buttons) to match the
app's accent color in dark mode. `Window.Background`, and every other WPF property, only paints
the *client area* - the title bar itself is drawn by DWM (the OS compositor), entirely outside
anything WPF's Style/resource system can reach.

**Fix:** Added `TitleBarColorizer`, a P/Invoke wrapper around `DwmSetWindowAttribute` with the
`DWMWA_CAPTION_COLOR`/`DWMWA_TEXT_COLOR` attributes (Windows 11 22000+ only - no-ops harmlessly on
older Windows). Needs a real HWND, so each window calls it from `SourceInitialized`, and
`ThemeService` re-applies it to every open window on a live theme change (mirroring how it already
re-applies the resource-dictionary palette swap).

## 2026-07-06 — Window.Background set via implicit Style silently didn't render; TabControl's own chrome ignored it too

**Issue:** Generic.xaml's implicit `Style TargetType="Window"` set `Background` to a themed brush,
but the header area (a transparent StackPanel sitting directly on the Window, above the
TabControl) rendered plain white regardless of theme - meanwhile `DisplayWindow.xaml`, which sets
`Window.Background` as a **local** attribute instead of relying on the implicit style, rendered
correctly. Separately, the `TabControl`'s own tab-strip area *also* rendered white despite a
`Background` `Setter` on it, for the by-now-familiar reason (see the Button/TabItem/ComboBox entry
below): its default template doesn't read `Background` at all for that chrome.

**Fix:** Set `Background` as a **local** attribute directly on both `<Window>` elements (matching
what already worked for `DisplayWindow`) instead of depending on the implicit `Style`. Gave
`TabControl` a real `ControlTemplate` (a two-row `Grid`: a `Border` for the tab strip, a separate
`Border` for the selected page's content) instead of a `Setter`, so the strip and the content area
can each have their own explicit, reliable background. Broader lesson for this codebase: don't
trust an implicit `Style` `Setter` for `Background`/`Foreground` on *any* control until it's been
visually verified - for `Window` specifically, prefer a local attribute.

## 2026-07-06 — A `<StaticResource x:Key=".." ResourceKey=".."/>` alias element silently failed

**Issue:** Tried to make several palette keys (`SurfaceBackgroundBrush`, `CardBackgroundBrush`,
etc.) all resolve to the same color as `AccentPrimaryBrush` by aliasing them via
`<StaticResource x:Key="Foo" ResourceKey="AccentPrimaryBrush" />` inside the dark palette
dictionary. Every `DynamicResource` binding against those aliased keys came back empty (rendered
as if the background were unset/white) instead of the aliased color.

**Fix:** Gave up on the alias and just duplicated the literal `SolidColorBrush` + `Color` value
under each key. Not fully root-caused given the time available - noting it here so a future
attempt at DRY-ing up palette values via aliasing knows this specific pattern is suspect and
should be checked carefully rather than assumed to work.

## 2026-07-06 — Button text silently used the wrong theme brush (Style Setter beat inherited Foreground)

**Issue:** Button.Foreground was set to `AccentPrimaryTextBrush` (white in light mode) via the
implicit `Button` `Style`, but the rendered text stayed dark. Root cause: `Button.Content` is
always a plain string in this app, so with no `ContentTemplate`, WPF auto-wraps it in an anonymous
`TextBlock`. That generated `TextBlock` matches the app's own global implicit
`Style TargetType="TextBlock"` (which sets `Foreground` to `TextPrimaryBrush` for ordinary body
text) - and a `Style` `Setter` on an element always wins over a `Foreground` value the element
would otherwise have *inherited* from an ancestor (here, the Button), regardless of how that
ancestor's value was itself set. So the button's own `Foreground` never had a chance to apply to
its own text.

**Fix:** Gave the `Button` style an explicit `ContentTemplate` (`<TextBlock Text="{Binding}"
Foreground="{Binding Foreground, RelativeSource={RelativeSource AncestorType=Button}}" />`) so the
text's `Foreground` is a real local value (via binding) on that specific `TextBlock`, which does
outrank a `Style` `Setter`. General lesson for this codebase: *any* control whose default content
wrapping produces a `TextBlock` (Button, CheckBox, TabItem headers, etc.) is at risk of the same
issue if the app also has a global implicit `TextBlock` style - inheritance alone won't reliably
carry a color through.

## 2026-07-06 — Button/TabItem/ComboBox default chrome ignores the Background property

**Issue:** Setting `Background`/`Foreground`/`BorderBrush` via a `Style` `Setter` worked fine for
`TextBox`, `ListBox`, and `DataGrid`, but had no visible effect on `Button`, `TabItem`, or
`ComboBox` - they kept rendering with plain system-gray chrome regardless of what the Setters
said. Root cause: those three controls' default templates paint their main surface using
classic-theme chrome elements (button/tab/combo "chrome" borders) that read from system theme
colors, not from the control's own `Background` property. A `Setter` only ever changes the
*value* of a dependency property - it can't make a template read a property it was never bound to.

**Fix:** Gave all three a full `ControlTemplate` override in `Themes/Generic.xaml` that explicitly
binds `Border.Background`/`BorderBrush` to `{TemplateBinding Background}`/`BorderBrush`. Lesson
for this codebase: when a themed Setter has no visible effect on a standard WPF control, suspect
the default template is ignoring that property rather than a resource-resolution bug.

## 2026-07-06 — Retemplated ComboBox: nested ToggleButton read a property that was never actually set

**Issue:** After adding the ComboBox `ControlTemplate` above, it still rendered as a flat
system-gray box instead of the theme's control background - a different bug from the one above,
in the same area. The inner `ToggleButton`'s own nested template read
`{Binding Background, RelativeSource={RelativeSource TemplatedParent}}` (i.e. "whatever
`Background` is set to on the `ToggleButton` element"), but the outer `ComboBox` template's
`<ToggleButton>` element never actually had a `Background`/`BorderBrush`/`BorderThickness`
*attribute* set on it - so that property was reading its own unset default the whole time,
regardless of what the outer `ComboBox.Background` resolved to.

**Fix:** Explicitly set `Background="{TemplateBinding Background}"` (and `BorderBrush`/
`BorderThickness`) directly on the `<ToggleButton>` element in the *outer* template - only then
does the *inner* template's own `{TemplateBinding Background}` have something real to read.
General lesson: when nesting a `ControlTemplate` inside another control that itself lives inside
a template, `TemplateBinding`/`RelativeSource TemplatedParent` on the inner template refers to the
immediate control (here, the `ToggleButton`), not the outer templated control (the `ComboBox`) -
a value has to be explicitly relayed onto that immediate control first, one hop at a time.

## 2026-07-06 — Double elimination: a losers-bracket "receiving" round mixes two different propagation paths into one node

**Issue:** `PropagateWinner`'s existing slot-assignment rule (`PositionInRound % 2 == 0` → slot 1,
else slot 2) only works when a target node's two inputs arrive via the *same* path (two winners-
bracket siblings, or two losers-bracket siblings) — position parity is exactly what disambiguates
those two siblings. A losers-bracket "receiving" round breaks that assumption: one input is the
survivor advancing from the previous LB round (via `FeedsIntoWinnerNodeId`) and the other is a
freshly-dropped winners-bracket loser (via `FeedsIntoLoserNodeId`) - two *different* paths landing
on the same node, where each source's own `PositionInRound` is unrelated to the other's and can't
tell them apart (both are often position 0, colliding on the same computed slot).

**Fix:** Added explicit `FeedsIntoWinnerSlot`/`FeedsIntoLoserSlot` (nullable int) fields to
`BracketNode`, set unambiguously wherever double-elimination wiring is built (survivor always
slot 1 in a receiving round, dropped loser always slot 2; parity still used for genuine sibling
pairs like round-to-round winners-bracket advancement and losers-bracket consolidation rounds).
`PropagateWinner`/`PropagateLoser` prefer the explicit slot and fall back to the old parity rule
when it's null, so single-elimination's existing wiring (which never sets these fields) is
unaffected.

## 2026-07-06 — Double-elimination bracket display needed grouping by (Side, RoundNumber), not RoundNumber alone

**Issue:** `TournamentStateService.RebuildRounds` grouped bracket nodes by `RoundNumber` alone to
build the UI's left-to-right round columns. That's fine for single elimination (one continuous
round sequence) but wrong for double elimination, where the winners bracket, losers bracket, and
Grand Final all reuse overlapping round numbers (e.g. WB round 2 and LB round 2 both exist) - a
plain `RoundNumber` grouping would have merged unrelated matches from different bracket sides into
the same visual column.

**Fix:** Group by the tuple `(Side, RoundNumber)`, ordered by an explicit side rank (Winners,
then Losers, then GrandFinal) before round number, and title each group with a side prefix
("WB Round 1", "LB Final", "Grand Final", "Bracket Reset") whenever `BracketDetail.IsDoubleElimination`
is true. Single-elimination brackets keep their original unprefixed titles ("Round 1", "Semifinals",
"Final") since `IsDoubleElimination` is false for them.

## 2026-07-06 — DisplayWindow: local property values silently defeated Style triggers

**Issue:** The read-only display window's winner-highlight (gold + bold) and "table open"
fallback text never showed up, even though the triggers looked correct. Root cause: WPF
dependency-property precedence - a value set directly on an element (`Foreground="White"`, or
`<TextBlock.Text><MultiBinding .../></TextBlock.Text>`) is a **local value**, and local values
always win over anything coming from a `Style`, including a `Style.Trigger`'s `Setter` for that
same property. Setting `Foreground="White"` as a local attribute meant the trigger's
`Foreground="Gold"` setter could never take effect no matter what condition it checked.

**Fix:** For the winner highlight, moved the default `Foreground="White"` into the `Style`
itself as a base `Setter` (not a local attribute), so the `DataTrigger`'s override can actually
compete with it. For the "Now Playing" fallback text, abandoned the trigger approach entirely
and instead computed the display string (`"Open"` vs `"{p1} vs {p2}"`) as a plain C# property
on `TableAssignmentRow` - simpler and avoids the precedence trap altogether. Lesson for this
codebase: prefer computing conditional display strings in the ViewModel over `DataTrigger`
`Setter`s targeting a property that's also set as a local value anywhere on the same element.

**Also:** the trigger was originally keyed off `IsComplete` (match finished) rather than which
player actually won, which would have bolded Player1's line even when Player2 won. Added
`IsPlayer1Winner`/`IsPlayer2Winner` to `MatchRowViewModel` so each line's trigger checks the
right thing.

## 2026-07-06 — New Match entities created mid-tournament failed with "FOREIGN KEY constraint failed"

**Issue:** Reporting a real (non-bye) match's score threw `DbUpdateException` / SQLite error 19
whenever it caused a new next-round `Match` to materialize (e.g. when a bye-advanced player's
semifinal opponent is finally decided). Root cause: EF Core's change tracker cannot tell a
brand-new entity from a pre-existing one purely by reachability when it's attached to an
*already-tracked* aggregate (our long-lived `Tournament` graph, loaded once and kept tracked for
the app's lifetime) - because our entities use client-generated GUID keys (`Guid.NewGuid()` in
the property initializer), a "non-default key + discovered only via navigation fixup, not via an
explicit `Add()`" entity gets marked `Modified`/`Unchanged` instead of `Added`. EF then emits a
no-op UPDATE (0 rows affected) instead of an INSERT, so when a sibling entity's FK (here,
`BracketNode.MatchId`) points at that phantom row, the FK constraint fails. This did NOT show up
at tournament-creation time because that path calls `_dbContext.Tournaments.Add(tournament)` on
a still-untracked root, which makes EF walk the whole graph and correctly mark everything Added
regardless of key values - the bug only bites when mutating an already-tracked, already-loaded
aggregate later.

**Fix:** `BracketGenerationService.RecordMatchResult` now returns the newly-materialized `Match`
(if any) instead of just mutating in place. Added `ITournamentRepository.TrackNew(object)`
(`_dbContext.Add(entity)`) so the Data-layer explicitly marks it `Added` before
`SaveChangesAsync()`. Same fix applied to `TournamentViewModel.AddTableAsync`, which had the
identical bug (silently never persisting new tables - no FK to trip over, so it failed quietly
instead of throwing). General rule for this codebase: any time code adds a new entity to a
collection navigation of an *already-tracked* entity (rather than to a fresh, unattached
aggregate later passed to `Add()`), it must be explicitly tracked via `TrackNew` before saving.

## 2026-07-06 — Bracket advancement treated a still-pending round-2+ slot as a bye

**Issue:** `BracketGenerationService`'s single "materialize match" helper treated *any* node
with an empty second slot as a permanent bye and auto-completed it. That's only true for
round-1 nodes (where an empty slot means the opponent seed doesn't exist). For round-2+ nodes,
an empty second slot just means the other semifinal hasn't been played yet - but the shared
helper auto-completed those too, cascading extra "byes" and inflating the bye count (caught by
`Core.Tests`: e.g. a 6-entrant bracket produced 4 byes instead of the expected 2).

**Fix:** Split the logic into `MaterializeRound1Match` (always creates the match immediately -
round 1 has complete information upfront) and `TryMaterializeAdvancedMatch` (only creates a
`Scheduled` match once *both* slots are actually filled; never auto-completes as a bye).

## 2026-07-06 — Nullable int TextBox bindings showed a red validation border when empty

**Issue:** `TextBox.Text` bound directly to a nullable `int` property (Fargo
Rate, APA 8-Ball/9-Ball skill) showed a red validation error border whenever
the field was empty, even though nothing was actually wrong — WPF's default
binding conversion fails to treat an empty string as `null` for `Nullable<T>`
targets.

**Fix:** Added `TargetNullValue=''` to those bindings in `MainWindow.xaml` so
an empty box round-trips to `null` instead of a failed conversion.

## 2026-07-06 — Editor panel didn't refresh immediately after Deactivate

**Issue:** Clicking "Deactivate" correctly persisted `IsActive = false` to
the database and disabled the button (`CanDeactivatePlayer` re-evaluated
correctly), but the "Active" checkbox in the editor panel kept showing
checked until the player was re-selected or the app was restarted —
`DeactivatePlayerAsync` mutated the entity and reloaded the grid, but never
re-pointed `SelectedPlayer` at the reloaded instance, so `Editor.LoadFrom`
never re-ran.

**Fix:** Mirrored `SavePlayerAsync`'s pattern in `DeactivatePlayerAsync`:
after `LoadPlayersAsync()`, re-select the same player by `Id` from the
freshly loaded collection, which re-triggers `OnSelectedPlayerChanged` and
syncs the editor.

## 2026-12-02 — A fan of connector lines drawn on one shared channel can't be traced

**Issue:** Every link leaving the same column was drawn down a single channel in the
column gap. Correct, but unreadable: the 16-entrant modified board showed eight
round-1 losers converging on four consolation boxes with no way to tell which match
filled which box, and the consolation winners' hand-off into the semifinals merged
into one rail with taps that all looked alike.

**Fix:** `BracketLayoutBuilder` now gives a fan one lane per box it feeds, the topmost
target taking the lane nearest its column - with the sources running in the same order
as their targets, that nests the fan, so the lanes stay parallel and nothing crosses.
The two families keep to separate strips of the gap (drops in the near half, in front
of the elbow riser; cross-column hand-offs in the far half) and a fan spreads to fit
its own count, so however many boxes it feeds, each still gets a line of its own.

## 2026-12-02 — A lane belongs to a gap, not to the column it leaves

**Issue:** Lanes were numbered per source column, which held while every fan stayed
in its own column's gap. A wide bracket hops a drop across the corridor into the gap
beside its *target*, and there another column's fan already had lane 0 - so on double
elimination at 16 and 32 entrants the losers final and the grand final's second feeder
both ran up lane x=1936 and could not be told apart.

**Fix:** `BracketLayoutBuilder` numbers lanes per (gap, family) over every link that
ends in that gap, still ordering by the target box so the fan nests.
`Lanes_NeverCoincide_AndEveryFeederJoinsItsTargetsLane` checks that rule (plus strip
membership, nesting and unbroken lines) on every double- and modified-elimination size,
so a routing change that lets two boxes share a lane fails the build.

## 2026-12-02 — `StrokeDashArray` lengths are multiples of `StrokeThickness`, not pixels

**Issue:** A dashed style of `0.5, 0.5` (which looks like sensible pixels) renders as dashes a
quarter of a stroke long on a 2px line - and on a board scaled down to 25% the whole pattern
disappears into a grey haze.

**Fix:** `BracketDashConverter` gives a long dashed run `10 6` on a 1.5px stroke - 15px on and 9px
off at 100% - deliberately coarse, because the board scales with the window's Fit and at 25% (a
32-entrant board) anything finer blurs into a solid hairline. Pick the dash pattern from the
thickness, then check it *at the smallest zoom Fit reaches for the biggest board*, not at 100%.
Dash caps are `Round`, which keeps each dash from thinning out as the board shrinks. Keep the
dashed stroke the same weight as the solid one: a heavier dashed stroke was tried and it made the
loser paths shout louder than the winners' progression.

## 2026-12-03 — A dash longer than its own segment draws solid

**Issue:** With one coarse dash pattern, every dashed stub shorter than a dash - the 11px drop
into the top of a box (half the display's 22px row gap), the 10px step out of a box into its drop
lane - was covered end to end by a single dash, so it drew as a solid tick. That undid the point of
the two line styles exactly where a reader checks whether a line is a drop.

**Fix:** The dash array is fitted to the segment (`BracketDashConverter`): the coarse projector
dash on the long runs, and on anything shorter than one dash-plus-gap a pattern that is one dash
then a gap sized to the remaining length (~55/45), so the stub starts solid and ends in a hole at
the box. Two consequences worth remembering: a fixed `StrokeDashArray` in a Style can't do this
(it has no idea how long the line is), and splitting the stub into two drawn pieces instead would
have quietly broken the tests that read the connector list as an unbroken route into each box.
The gap must stay wider than the stroke, because `StrokeDashCap="Round"` grows a dash by half a
stroke at each end and eats that much out of the gap.

## 2026-12-03 — Click-to-trace: read the click in *preview*, and keep connectors tagged

**Issue:** Wiring "click a match to trace its path" to the box template didn't work, and the first
design had two traps. (1) `BracketPanZoom` captures the mouse on the bracket `ScrollViewer` the
moment a drag begins - including a drag that starts on a card, which is deliberately allowed - and a
captured mouse delivers its release to the capturer, not to the box that was pressed, so a
`MouseLeftButtonUp` handler on the canvas never fires. (2) A connector is just two points: once a
fan of dashed links shares a gap there is no way to tell from the geometry which link a segment
belongs to, so "is this line on the traced path?" had no answer.

**Fix:** The press/release pair is read from the `ScrollViewer`'s **preview** events, which run on
the way down before the capture starts, and the box under the pointer is resolved by walking up to
the first `FrameworkElement` whose `DataContext` is a `PositionedMatchViewModel`. A press inside a
`TextBox`/`ComboBox`/`ButtonBase` is dropped (typing a score must not re-trace the board) - reuse
`BracketPanZoom.IsInteractiveOrigin` rather than duplicating that list - and a release more than 4px
from the press is a pan, not a click. Connectors gained `FromNode`/`ToNode`, filled by the builder's
`AddSegment`: a segment is on the path when both ends are, which is exact and needs no geometry
heuristics. The path itself is walked forwards and backwards **separately**; one undirected walk
would also light the sibling match that feeds the same later round.

The canvas Grid also needs `Background="Transparent"` for this: an empty-area click is only
hit-testable through a background, and that click is what clears the trace. The click-gesture tests
construct real WPF elements (`ScrollViewer`, `ContentPresenter`, `TextBox`), so they run their body
on an explicit STA thread and rethrow the failure on the test thread with
`ExceptionDispatchInfo` - a plain `Thread.Join` would swallow an assertion failure and the test
would pass while proving nothing.

<!--
Entry format:

## YYYY-MM-DD — Short title of the issue

**Issue:** What went wrong / what was discovered.

**Fix:** What was changed to resolve it.
-->
