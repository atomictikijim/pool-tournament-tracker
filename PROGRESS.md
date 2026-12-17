# Progress

Tracks what's changed and what's next during development. Newest entries at
the top of each section.

## Current status

v0.97: **the first start on a new version keeps a protected backup.**

An update can run a database migration. The startup copy that guards it was an ordinary backup,
so twelve newer copies (about two hours of play) could delete it before anyone noticed the
upgrade had damaged something. The first start on a different version now takes a copy that the
ordinary clean-up never deletes.

- The app records the version that last opened the data in `last-version.txt` beside the
database. When the running version differs (an upgrade or a downgrade), it takes a copy named
  `tournaments-<stamp>-before-<version>.db`, for example
  `tournaments-20261217-093000-before-0.97.db`, before migrations run.
- Pruning skips any copy whose name carries `-before-`, so the pre-upgrade copy stays in the
  Backups list and can be restored with the usual **Restore selected…** button after any amount of
  later play. A fresh install with no database still writes no backup.
- The version is recorded only after the migration succeeds, so a failed upgrade tries the
  protected backup again on the next start. A backup or marker failure is logged and never blocks
  startup.
- Tests cover the file name and stamp, the suffix when the same second and version repeat, the
  never-pruned copy across four newer backups with a three-copy limit, a missing database and a
  version with path characters, plus the marker file's read, write and failure cases.
- The release workflow's test step now leaves out the two winget manifest tests: the manifest for
  a new version is written from the built setup's hash after the release is published, and CI
  runs the full suite on that commit.

v0.96: **the installer can be signed.**

Windows SmartScreen warns on every download of a setup file with no signature, and the release
shipped one. The build can now sign the app and the setup, check both signatures, and say plainly
when it ships unsigned.

- `./build-installer.ps1 -Sign` signs the app exe before Inno Setup packs it and the setup after
  compiling it. The certificate comes from a .pfx file (`PTM_SIGN_PFX` with
  `PTM_SIGN_PFX_PASSWORD`) or from a certificate already in the Windows store
  (`PTM_SIGN_THUMBPRINT`). With `-Sign` and no certificate, the build stops before it publishes.
- The release workflow signs by itself when the repository holds the secrets
  `PTM_SIGN_PFX_BASE64` and `PTM_SIGN_PFX_PASSWORD`. Without them the release still publishes, and
  the log says the setup is unsigned.
- The signing script never writes the password out, and the repository now ignores `*.pfx`,
  `*.p12` and `*.cer`.
- **This release is not signed yet.** A certificate is the one part a person must get. README.md
  lists the free open-source route (SignPath Foundation), Azure Artifact Signing and a bought
  certificate.
- Tests run the guard: without a certificate it stops and names what is missing, and a release
  allowed to go unsigned says so without failing.

v0.95.3: **a test opens the money window and ticks a place.**

The money window had no test that worked its controls. The v0.66 picker showed that a binding can
undo a tick, and only the running window can show that it does not. This release adds the test; the
app itself is unchanged.

- The test opens the real window on its own thread, with the app's own colours and converters.
- It reads the open window: **Alt+E**, **Alt+O**, **Alt+P** and **Alt+S** are there, each caption
  points at its box, and each box and each **Paid** tick carries the name a screen reader reads.
- It ticks a place the way a keyboard does, then checks that the tick stays on, the money is
  recorded on the entrant, the save is asked for and the second button reads **Close**. A tick made
  on the row shows in the window, and a typed fee reaches both the row and the summary line.
- The old test read the window's markup. The new one replaces it, so the copy of the window file that
  the tests needed is gone.

v0.95.2: **the money window works from the keyboard and a screen reader.**

The window's captions were plain text, so no key reached a box, and the Paid tick had only a
tooltip - which a screen reader does not read out. Nothing about the money changed; this is an
accessibility fix.

- Each caption is a **Label** aimed at its box: **Alt+E** reaches the entry fee, **Alt+O** the host
  fee, **Alt+P** the payout places and **Alt+S** saves. The label also becomes the box's name for a
  screen reader.
- Every **Paid** tick is named "Prize paid to <person> for <place>, <amount>", built from the row, so
  a listener knows which hand-out the box records. Each percentage box is named with its place.
- Esc still cancels or closes, so the second button needs no key of its own.

v0.95.1: **a payment shows its time, not only its day.**

Two prizes handed over in one evening printed the same date, so the paid list and the payout sheet
could not say which came first. The time was already stored on the entrant, so this is a display
change only: no new field and no migration.

- The note under a ticked place on the money window reads "paid 12/9/2026 8:30 PM", and a
  taken-back record reads "tick cleared 12/9/2026 8:40 PM". The status line after an untick names
  the same day and time.
- The payout sheet's last column is now **Paid at** and reads "9 December 2026 20:30" - the local
  day in invariant English, the time in 24-hour form, so a sheet filed with the league's records
  reads the same on any PC.

v0.95: **a backup can be written to a second place.**

Every copy the app made lived beside the database on the same disk, so a disk failure took the
data and all of its backups together. The Backups window could show the folder so the user could
copy a file by hand, but nothing in the app did it.

**Save a copy elsewhere…** writes the highlighted copy into a folder the user picks: a memory
stick, a second drive, or a folder that a cloud app syncs. The copy is checked straight away - it
is opened and its rows are counted - and the status line names the file. A file of the same name in
that folder is never replaced; the copy takes the next free name, so an older copy on the stick
survives. A copy that fails its check is deleted rather than left behind looking usable.

When the chosen folder is on the same drive as the data, the status line says so: a disk failure
still takes both copies. A missing folder, such as a memory stick that was pulled out, is reported
in the same line and writes nothing.

v0.94: **a backup can be tested before it is needed.**

The Backups window could restore a copy but never say whether the copy was readable. A damaged file
was found at the worst moment: after the data it was meant to replace was already lost.

**Test this copy** opens the highlighted file read-only, runs the same integrity check the restore
uses, and counts its rows: tournaments, players, teams and matches. The status line says what the
copy holds, or why it cannot be read. The live database is not touched and the list is unchanged.

A copy taken before a table existed counts that table as none, so an old file still tests clean. A
file that is not one of this app's backups, or that has gone missing, is reported in the same line
instead of being thrown at the window.

v0.93: **a start after a crash says what was in play.**

The app repaired nothing and said nothing: after a power cut the director saw the same window as
after a normal close, with no sign that the last run ended early or which match was on a table.

A run now writes a small marker file as it opens and deletes it on a normal exit. A marker still on
disk at the next start means the last run was cut short, and a note appears above the tabs: when
that run started, every match the record still shows as playing (names, score, table, round), a
ring game's rack and shooter, or a chip event's remaining players, and what to check - the scores
against the paper sheet, any money ticks that were saved, and **Check data…** for leftovers. It
changes nothing by itself, and **Close** hides it until the app is opened again.

The note is built from the saved rows only, so it never claims more than the database holds. An
archived event is not in play. A marker that cannot be read or written is ignored, so the note can
never be the reason the app does not open.

v0.92: **the money window's Cancel stops calling itself Cancel after a tick.**

A tick saves at once, on the person who received the money - but the button under the list still said
Cancel, and pressing it closes the window with the tick kept. The director could believe the tick was
thrown away, or believe Cancel had undone it.

Once any place holds a recorded hand-out, the button reads **Close**, and a line under the paid list
says why: "A tick is saved the moment you make it, so Close keeps it. Only the fee, the host cut and
the places wait for Save money." That is also true when the window opens on a place that was paid
earlier, so the label follows the records rather than only this visit, and a taken-back tick still
counts as saved.

The label is derived (`HasSavedTick` from the paid rows' records), refreshed with the rest of the
window, so a tick, an untick and a rebuild after a save all reach it. The tests check Cancel before
any tick with no note, Close and the note after a tick, Close after a taken-back tick, and Close on a
window opened over an existing hand-out.

v0.91: **the pay table can print its own sheet.**

v0.87 to v0.90 gave the money window each hand-out, the shortfall and the night's total, but all
of it stayed on screen: the Export... dialog printed the results, the standings and the round sheet,
never the money. The pay table kept the night's figures by copying them.

**Payouts** is a fifth Export section: one row per place that pays a prize, with its place, the
entrant, what the place pays now, what was recorded as paid and the day it was recorded. A
hand-out whose tick was taken back stays on the sheet with "(taken back)" beside its date, because
the money really was given. It reads the same `PrizePayoutService.ComputePayouts` call the money
window lists, so the printed sheet and the screen cannot disagree, and it writes
`...-payouts.csv` beside the other sections or prints on the same page.

The section is offered once a place has a prize to pay - not before an elimination bracket's final
is played, and not with no fee or no places set - and is greyed out with that reason otherwise.

The tests check the paid row, the unticked row with its two empty hand-out cells, a taken-back
record, the absent table for a bracket with no prize and for a finished event with no fee, and
that the dialog offers the section, writes it as its own CSV and greys it out with its reason.

v0.90: **the money window adds up what is still to pay.**

v0.88 and v0.89 made each hand-out visible row by row, but the pay table had to add the lines up
itself at the end of the night: which places are still unticked, and how many entry fees are still
short.

One line under the paid list now does that sum: "Still to pay: 1st place ($24), 2nd place ($12) and
$30 in entry fees from 3 entrants - $66 in all." The places part names every place not ticked as
paid, with the amount it pays now (a tied place is added up under its one label), and the fees part
counts each playing entrant's shortfall against the fee typed in the box - an overpayment never
cancels someone else's debt, the same rule the roster header follows. The line hides while nothing
is owed.

The line reads the live values, so a tick or an untick moves it at once, a collected fee moves it
after a save, and typing a new fee moves the entry-fee figure as the box changes.

The tests check the full line for an unpaid round robin, that a tick takes a place off it and an
untick puts it back, that a bigger fee raises the fee part, and that an elimination bracket with no
places to pay yet shows only the entry fees.

v0.89: **a paid row shows what was handed over beside what it pays now.**

v0.88 kept the record when a tick was taken back, so a place could hold an amount that no longer
matched what it pays. A fee or place change moves every place's amount but never the money already
handed out, and the only sign of the gap was the old figure inside the "paid 12/9/2026" note.

A row whose record and current amount differ now says both in one short line under the note:
"recorded $24, now $30". The row itself still shows what the place pays now, so the pay table sees
the shortfall without reading the note, and the line disappears while the two amounts agree. The
difference is not paid by itself - the line only names it.

The line is rebuilt with the paid list after a save, and a tick or untick refreshes it at once. The
test pays 1st ($24 of a $40 pool), raises the fee so the place pays $48, and checks the line reads
"recorded $24, now $48" while an unrecorded place keeps no line.

v0.88: **a taken-back tick keeps its record.**

v0.87 let a place be ticked as paid, but unticking it cleared the amount and the date, so one
mis-click erased the proof that money had changed hands. Unticking now keeps the record: the amount,
the day it was paid and the day the tick was cleared stay on the entrant
(`PrizePaidClearedAtUtc`, migration `AddPrizePaidClearedToEntrant`), and the note under the row reads
"1st place (Ann Lee, $24), paid 12/9/2026 - tick cleared 12/9/2026".

The board and the Display window read the record's state (`TournamentEntrant.IsPrizePaid`), so a
taken-back tick is not "(paid)". The window's warning names taken-back places on their own line, and
ticking the place again records a fresh payment. The tests cover the kept record, the fresh tick, and
the board row that stops saying "(paid)".

v0.87.1: **an unpaid prize row keeps no blank line.** Every row on the **Money...** paid list reserved
a line for the "1st place (Ann Lee, $24), paid 12/9/2026" note, so the unticked places had a gap
under them and the list read as unevenly spaced. The note collapses when it has nothing to say, so a
row is one line until it is ticked. No rule changed: the amount, the tick and the warning are the
same, and the window is 31 pixels shorter with one place paid.

v0.87: **a prize place can be recorded as paid.**

v0.86's money window only warned when the whole event had finished, because the app kept no record of
money handed out. **Money...** now lists every place that pays money, with a **Paid** tick beside it.
Ticking saves at once, on the entrant who holds the place, and unticking clears it - the same rule the
roster's entry-fee Paid box follows.

The warning then names those places: "Recorded as paid: 1st place (Ann Lee, $100), paid 12/9/2026.
Saving changes what a place is worth; money already handed out is not adjusted." It shows at any
status, so a place paid during the evening is called out while the event is still running. The
finished-event warning stays as the fallback for an event that has been played out with nothing
recorded.

The record lives on `TournamentEntrant.PrizePaid` / `PrizePaidAtUtc` (migration
`AddPrizePaidToEntrant`), so a corrected result never invents or erases a payment: the entrant keeps
what they were given, and the place is read from the finishing order. The board's Prize Payouts panel
and the Display window mark a settled row with "(paid)".

A Round Robin or Chip Tournament lists its places as soon as its standings exist; an elimination
bracket lists them once its final has been played, because until then there is no finishing order to
pay, and the window says so. The tests cover the tick and its save to the database, the named warning
while the event is running, the untick, a fee change after a payment, and the bracket with no place to
pay yet.

v0.86: **a running tournament's money can be corrected.**

The entry fee, the host's cut and the paid places were frozen the moment a match started, because
Edit Tournament rebuilds a tournament from the form and would throw away the field and every result.
A late entry, a fee agreed at the door or a printed hand-out often needs them changed after play has
begun.

**Money...** beside Edit Tournament on the Tournament tab opens them in their own window, at any
status - Not Started, In Progress or Completed. It writes the fee, the host's cut and the places
alone: the entrants, the tables, the bracket, the published round starts and every score stay exactly
where they are. The Prize Payouts panel and the roster's collected line re-read straight after the
save.

The window warns before the save when money may already have moved. A finished event names the
places that may already have been paid out and says money already handed out is not adjusted, and
entry fees already ticked as paid are named too - they stay on each entrant, and only what is still
to collect follows the new fee.

The offer follows the format: Ring Game keeps its money in its own buy-in ledger and Modified Single
Elimination is a no-prize qualifier, so neither shows the button, and a locked tournament hides it.
The tests cover the preview, a change after the start with the entrants, matches and bracket left in
place, the replaced places, both warnings, the 100% rule, the refused values, and the formats and the
lock that do not offer it.

One read was missing: `TournamentRepository.GetByIdAsync` never loaded a tournament's prize places,
so they are now included - the money window starts from the saved places, and the payout panel reads
them after a restart too.

v0.85: **two rows for one player can be joined.**

The roster allowed two "John Smith" rows, and nothing joined them. A player entered under two rows
had their season history split in two, and a tournament seeded by rating could rank the same person
twice - once with a Fargo rating and once without.

**Players → Merge…** joins them. Every tournament entry of the removed row moves to the kept row, so
the entrant keeps its id and every match, score and table stays exactly where it was. A blank
Fargo/TAP/APA rating on the kept row is filled from the removed row; a value the kept row already has
always wins, so a merge is not an edit. The removed row is deleted.

One event cannot hold one person twice (they would play themselves), so an event that already has the
kept player keeps its duplicate entry and is named in the status line. The duplicate row then stays,
with only the entries that could not move.

620 tests green (293 Core, 29 Data, 298 App; 6 new), build clean with 0 warnings, version stamps
agree at 0.85.

The tests cover the moved entries with a completed match still on its own entrant, the fill-the-blank
rule, the event that holds both, the same-row refusal, the window's summary and button state, and the
status line after a real merge.

v0.84: **a repair's copy survives the clean-up until the app closes.**

The copy a repair takes is an ordinary backup, so the twelve-copy pruning could delete it once twelve
newer copies existed - about two hours of play with the ten-minute tick. A long evening is exactly
when a wrong repair is noticed late, so the undo could be gone before it was needed.

A repair copy is now kept out of the pruning for the rest of the run. The list of kept copies lives
in memory only, so it dies with the app: after the next start the copy is an ordinary backup again
and the usual count applies. Every other copy still prunes as before, and a kept copy does not push
out the newest twelve.

613 tests green (293 Core, 25 Data, 295 App; 1 new), build clean with 0 warnings, version stamps
agree at 0.84.

The new test creates a repair copy, adds four copies past a three-copy limit, checks the repair copy
survives and is still reported as kept, then drops the kept list (what closing the app does) and
checks the next clean-up takes it. The data-check test also asserts the repair's file is kept.

v0.83: **a repair saves its own copy of the data first.**

"Repair all" changes what a season's records say, and the copy that could undo it was the one the app
made at startup or at the last ten-minute tick - hours old when a repair runs during play. A wrong
repair noticed later could then only be undone by a restore that also threw away the play since.

The data check now copies the database to the backups folder **before the first change**, and the
window names the file with its full path. **Repair all** does not run at all when the copy cannot be
taken: no backup, no change. The copy is an ordinary backup in the same list, so it is restored the
same way as any other, and the usual twelve-copy pruning applies.

612 tests green (293 Core, 24 Data, 295 App; 2 new), build clean with 0 warnings, version stamps
agree at 0.83.
Checked end to end in the real Data check window, over a temp database seeded with two leftovers:
Repair all -> "Repair 2 problems?" -> Yes wrote `backups\tournaments-2026....db`, the window then read
"No problems found." with that full path in its status line, and the copy still held both leftovers
while the live file held one. The button and the message box were clicked with UI Automation, not the
mouse, and the window was rendered off-screen - its layout was inspected from the image.

v0.82: **the status check only moves a status forward.**

v0.81's check flagged four old events in a real database as status mismatches. Checked one by one,
none was a status anyone set: the app has no action that sets a status by hand. Two were marked
In Progress with nothing played (a leftover of an old rule), one had finished matches saved without
timestamps (so the check read them as "not started"), and one had a stray match left behind by an
earlier bracket (so a finished event looked unfinished). All four were the check reading too much
into the data, and the repair would have moved a status *back*.

The rule now matches the normal flow:

- a status is only corrected when it has fallen **behind** its matches - Not Started -> In Progress
  once a match is finished or running, and -> Completed once every match in the bracket is in;
- a status that is **ahead** of its matches is never reported: a repair cannot undo a status the
  director chose, which also means an event marked Completed with a match still open is left alone;
- a finished match counts even without timestamps, because old rows and byes were saved that way;
- for a bracket format only the matches the bracket still owns are read, so a stray match from an
  earlier bracket cannot hold the status back.

610 tests green (293 Core, 24 Data, 293 App; 3 new), build clean with 0 warnings, version stamps
agree at 0.82.
Checked against a copy of the real database (the live file was not opened): all four events now come
back clean, and the copy's check reports no problems at all.

v0.81: **old leftovers can be found, and the obvious repair offered.**

Three table-rule bugs shipped between v0.65 and v0.67. A database that lived through them can still
hold their leftovers, and nothing in the app looked for them. **Backups → Check data…** now scans every
tournament, without change tracking, for the three things that can be wrong:

- **A table picked for two unfinished matches.** The match already on the table keeps it (one in progress
  first, then the earliest start), and the others lose their table pick.
- **A match finished before its feeder.** A result cannot stand when the match that feeds it never
  finished, so the completed match is reopened: the score and times stay, the winner is cleared, and it
  waits for a Finish it can actually have.
- **A status that disagrees with the matches.** The status is set from the matches: Completed once every
  played match is in, In Progress once anything started, Not Started before that. Ring Game and Chip
  Tournament keep their status from their own game state, so they are not judged by matches.

Each row names the tournament, the kind of problem, what is wrong and the repair. **Repair all** applies
them after a confirmation, one tournament at a time in its own context and save, then checks again and
shows what is left. Nothing else is changed: names, scores and entrants stay as they are.

A **locked** tournament is not checked at all, and the dialog says how many were skipped: its record is
final by the director's decision, and a repair is an edit. Unlock it, then check again. A database that
cannot be read is reported in the window, not thrown.

607 tests green (290 Core, 24 Data, 293 App; 11 new), build clean with 0 warnings, version stamps
agree at 0.81.
The dialog was rendered off-screen with two seeded leftovers: two rows ("Table double-booked" and
"Status mismatch") with their repair lines, the summary "2 problems in 2 tournaments.", and the note
about the one locked tournament. The real window was not clicked, so the confirmation and the repair
button were not exercised through the UI - the repair is covered by the view-model and SQLite tests.

v0.80: **the app knows when a newer release has been published.**

Every release is published on the project's GitHub page, and the app's only notice of one was a
person checking the web. At startup the app now makes one request for the **latest published
release**, compares its tag with the version the build was made with, and - only when the release is
newer - shows **"Update v0.80 available"** in the header. The button opens that release's page in the
browser. Nothing is downloaded or installed: the page is where the installer and the notes are.

The check is quiet by design. No published release, no network, a slow answer, a proxy in the way or
a body that is not JSON all end the same way: no notice, no dialog, and the app opens exactly as it
does with a connection. Only a definite answer changes the header - a newer release shows the button,
and a definite "up to date" clears an earlier notice (an app that was updated and reopened). The
release API leaves out drafts and pre-releases, so a pre-release never offers itself as an update.

The version it compares comes from the build's `<Version>` through `AppVersion`, which also fixes the
About window: it read the fixed `<AssemblyVersion>` (0.70), so it had been showing "Version 0.70" for
ten releases. Both now read the informational version, which is `0.80` for this build.

596 tests green (282 Core, 24 Data, 290 App; 6 new), build clean with 0 warnings, version stamps
agree at 0.80.
The header was rendered off-screen from the real `MainWindow` (the harness approach in NOTES.md) at
1180 px with a stub reporting v0.99: "Update v0.99 available" sits between Backups and About with the
rest of the header unchanged and nothing clipped. The real window was not clicked, so the button's
browser launch was not exercised - the URL it would open is asserted in the view-model test instead.

v0.79: **a finished tournament can be locked, and stays exactly as it finished.**

A completed event was still open to quiet changes: a result could be reopened, the event date moved,
an entry fee unticked, a table added. Nothing stopped a stray click from rewriting a record that was
meant to be final. A finished tournament now has a **Lock** on the Tournament tab: one confirmation,
and every write against that event - Start, Finish, Reopen, the event date, the entry roster's Paid
ticks, Add Table, table assignments, published round starts and the Ring/Chip result buttons - is
refused with a line that says why. The lock is a flag on the tournament (`IsLocked`, with
`LockedAtUtc`, migration `AddTournamentLock`), so it survives a restart and the list shows
"Completed  ·  Locked" beside the name. Only **Unlock**, with its own confirmation, lifts it.

The buttons follow the flag rather than only failing on click: a locked event's completed matches
show no Reopen, its Paid boxes are disabled, the date box and Save date are greyed and Add Table is
disabled, with a short banner under the date saying the record is read-only. There is a second net
below the UI: `BracketGenerationService.ReopenMatch` throws for a locked tournament, so no future
caller can correct a locked result by another route.

**Locking is deliberate, not automatic.** A director who finishes a match and sees a wrong score must
still be able to reopen it, and the app's own reopen flow is built on a completed event staying
editable; an automatic lock would turn every correction into unlock-then-lock and would surprise the
person running the event. Only a Completed tournament can be locked, so a running board can never be
frozen by mistake.

590 tests green (282 Core, 24 Data, 284 App; 5 new), build clean with 0 warnings, version stamps
agree at 0.79.
The lock was rendered off-screen from the real `MainWindow` (the harness approach in NOTES.md): the
list reads "Completed  ·  Locked", the toolbar offers Unlock instead of Lock, the banner sits under
the event date, the date controls and Add Table are greyed, and the completed match shows no Reopen.
The harness set the status to Completed by hand, so the scheduled matches it left on the board are
not a real finished event - the lock state is what that render was for.

v0.78: **a player's record follows them from event to event.**

Every result already lives in its own tournament: the standings panel ranks the field in front of
you, and the export prints that event - but a league night asking "how has Alice done this season?"
had no answer. The Players tab now has a **season drill-down** beside the roster: pick a player and
the panel gives the events they entered and actually played in, their won/lost record and win rate,
their place in the season standings, the whole standings list, and a head-to-head line against every
opponent they have met.

It reads rows that already exist - `TournamentEntrant` ties a player to an event, and each `Match`
keeps both sides and the winner - through Core `PlayerHistoryService`. A match counts only when it is
Completed with two sides: a bye is nobody beaten, a running match is not a result yet, and a forfeit
counts as the win or loss the bracket gave it. An entry is not an attendance: an event counts as
played in once the player has a match on a table there, so a roster spot for next week (or a
withdrawal before play) is an entry without an attendance. Archived events still count - they
happened, and archiving only hides them from the working list.

The read goes through a new `ITournamentRepository.GetHistoryAsync`, which loads only entrants and
matches (no bracket, tables or prizes) and does it **without change tracking**. The tournament open on
the board is already tracked by the app's single DbContext, and a season read must not hand it a
second, editable copy of every event. The panel re-reads when a player is selected and when the
Players tab is opened again, so a result finished on the Tournament tab is never stale, and a slow
read for an earlier selection cannot overwrite a newer one.

585 tests green (280 Core, 23 Data, 282 App; 11 new), build clean with 0 warnings, version stamps
agree at 0.78. The Players tab was rendered off-screen from the real `MainWindow` (the harness
approach in NOTES.md) over a database with a running event, an archived event and a small finished
league: the panel fits its 340 px column with the summary, six standings rows and the head-to-head
grid, and with no player selected it shows "Select a player to see their season history." The real
window was not clicked; the grid's `SelectionChanged` handler drives the panel in the app, while the
harness set the view-model's selection directly.

v0.77: **the export can say what each table actually did.**

A finished match keeps the table it played on, but nothing read that back: after the event there was
no answer to "how many matches did Table 4 get through, and where were the slow ones?". **Table
history** is a fourth Export section: one row per table with the matches it ran, its average match
length in whole minutes, and how many of its matches had their result reopened.

The numbers come from `Match.TableId` and the matches' own start and finish times - no new store, no
recomputation of anything a panel already shows. The average uses the same rule as the PACE
projection (`TournamentPaceService.MinimumCountedDuration`): completed played matches only, so a
forfeit (which never went on a table) and a match stopped seconds after it started cannot make a
table look faster than it is. A table that ran nothing is still listed with a blank average, and
tables sort in board order - Table 2 before Table 10 - because that is how a director reads the room.

**Disputes needed one piece of data that did not exist.** Reopening a result keeps its score and
timestamps, so after a correction the match is indistinguishable from one that was never questioned.
`Match.ReopenCount` (new column, migration `AddMatchReopenCount`) is incremented by
`BracketGenerationService.ReopenMatch`, so the count survives the reload and the history can report
it. A match counts once however many times it was reopened - the question is whether the result was
challenged, not how many attempts the correction took. In the export the section is greyed out with
a reason until a match has been played on a table, and in a CSV export it writes
`...-table-history.csv` beside the other sections.

574 tests green (273 Core, 21 Data, 280 App; 12 new), build clean with 0 warnings, version stamps
agree at 0.77. The dialog was rendered off-screen from the real `ExportWindow` (the harness approach
in NOTES.md): on the 8-player event with one finished match on Table 1, Table history is the only
section offered - ticked, with the other three greyed and their hints in place - and Export is
enabled; on the event with nothing played it is greyed with "Table history appears once a match has
been played on a table." The extra row fits without pushing the buttons off, because the dialog is
`SizeToContent` height.

v0.76: **the Display tells the room who's next, not just who's on a table.**

Now Playing answers "what is being played" - but a table with nothing on it just reads "Open", so
calling the next match meant scanning the bracket on the wall. The bracket Display now carries a
**Next Up** strip under Now Playing: the matches that are actually ready to start (both players known,
nothing played), in the order the board plays them - the printed match number on a Modified board, the
bracket's round-then-position order everywhere else. Each card names the players, the round, and the
table where one has been picked ("Semifinals  ·  Table 3"), or "table to pick" until it has one,
because a match can be ready to call before a table is assigned to it.

Placeholder boxes never appear: a later round whose entrants are still TBD has no match to start, and
the same `IsStartable` flag that gates Start on the operator's board decides the list. It follows the
board live - a Start takes a match off, a Finish lets the next one on, a table pick updates its card -
through the same `State.Rounds`/`State.Tables` notifications the bracket already uses. The strip caps
at six cards with "and N more waiting", so a sixteen-player opening round doesn't push the bracket off
the projector, and it is hidden for Ring Game and Chip Tournament, which have their own Next Up queues.

562 tests green (267 Core, 19 Data, 276 App; 4 new), build clean with 0 warnings, version stamps agree
at 0.76. The strip was rendered off-screen from the real Display window (the harness approach in
NOTES.md): three cards beside a full 8-player bracket at 1280x800, reading "Round 1  ·  table to
pick", with the bracket still fully visible below. The v0.73-v0.75 Tournament-tab controls were
rendered the same way: Delete/Archive/Duplicate/Export fit on one line in the 340 px column, the event
date row fits under them, the round sheet's Assign tables button fits the header, and the archived
state shows Restore with Archive correctly disabled.

v0.75: **next week's tournament is a copy of this week's, not a re-entry.**

A weekly league sets the same tournament up every week: same format, same tables, same fee and payout
split, same roster. Nothing in the app helped with that - Edit Tournament rewrites the tournament it is
open on, and creating a new one means re-ticking the field and retyping the money rules each week.
**Duplicate** on the Tournament tab makes a new tournament from the selected one. It copies the game
and format, table count and labels, entry fee, host cut, payout places, sudden-death limit and the
roster (players or teams, in the same seed order), plus a Ring Game's buy-ins or a Chip Tournament's
starting chips and skill ranges; then it draws a fresh bracket or schedule from that field with the
same Core generators creation uses.

**Nothing played comes across.** No matches, scores, results, entry money, withdrawals, chip/ring game
log or published round starts - so the copy starts Not Started, with an empty board the director can
adjust. It is named "<name> (copy)" and opens on the Tournament tab, ready for Edit Tournament to
rename it. Copying the results would have given the same night a second home; the point is the setup.

558 tests green (267 Core, 19 Data, 272 App; 4 new), build clean with 0 warnings, version stamps
agree at 0.75. The new button was not rendered or clicked: the toolbar is a `WrapPanel` in a fixed
340 px column and the button is ~70 px, so it folds onto the next line rather than overflowing.

v0.74: **a whole round gets its tables in one action, not one picker at a time.**

The round table sheet (v0.69) lists the live round in match order with a picker and Start on every
row, which still made setting a round up a string of small picks: twelve boxes meant twelve drop-downs
before a single match could start. **Assign tables** on the sheet now does the whole round at once.
Core `TableAssignmentService.PlanAssignments` is the same rule the pickers already use, applied in
bulk and kept pure: it walks the round's matches in match order, skips anything already playing,
already picked, or with no opponent yet, and gives each remaining match the next free table - where
"free" is exactly what the picker would have offered, so a table in play or picked for another box is
never handed out. When the free tables run out, the leftover matches keep waiting rather than sharing
one.

The picks go through the boxes' own rows (`MatchRowViewModel.ApplyTableAssignment`, which deliberately
does not raise `TablePicked`), so the box labels, every picker's list and the sheet's chips follow in
place - and the batch is saved once instead of once per pick. A pick the director already made keeps
its table: assigning never shuffles their choices. The status line reports what happened ("Assigned a
table to every match still to start in Semifinals", or how many are "still waiting for a free
table"), and a failed write still shows the table-assignment error rather than a false success.

554 tests green (267 Core, 19 Data, 268 App; 9 new), build clean with 0 warnings, version stamps
agree at 0.74. The new button was not rendered or clicked: it shares the sheet header's wide
right-hand column (well over a thousand px at the default window size) with the summary line, so it
fits by arithmetic rather than by eye.

v0.73: **a tournament can be put away instead of destroyed, and brought back unchanged.**

Deleting a tournament was the only way to get one off the list, and it took the bracket, the matches,
the tables and every result with it - so a mis-click on the wrong row cost a whole event's history,
recoverable only from a database backup (which also rolls back everything else done since). Archiving
is that same "get it out of the way" without the loss. `Tournament.IsArchived` (+ `ArchivedAtUtc`, one
migration) is a flag on the row itself, so `TournamentRepository.SetArchivedAsync` writes those two
columns and nothing else: every match, entrant, table and bracket node stays exactly where it was, and
restore cannot rebuild or lose a result. It is deliberately not a copy or a move - a copied tournament
would give the same results a second home, and a move would be the delete it replaces.

**Archive** sits beside **Delete Tournament** on the Tournament tab and confirms first ("nothing is
deleted"). Archiving leaves the tournament off the working list *and* off the board, so the Display
falls back to "No tournament selected" rather than projecting an event that was just put away. It is
reachable again through a new **Archived** choice in the Status filter: archived rows are excluded
from All and from every status choice, which is what makes putting an event away mean something.
Selecting one under Archived loads it back for viewing or exporting, and **Restore** clears the flag,
switches the filter back to All and re-selects it - in the same rows it always had. Edit Tournament
stays unavailable while archived, since that path rewrites the tournament. Permanent delete is still
there for what really should go, with its cannot-be-undone confirmation.

545 tests green (262 Core, 19 Data, 264 App; 8 new), build clean with 0 warnings, version stamps
agree at 0.73. The new buttons and filter were not rendered or clicked: the Tournament tab's toolbar
is now a `WrapPanel` because the fixed 340 px column cannot hold four buttons at once (~275 px for
Delete + Archive + Export, with Edit Tournament folding onto a second line while it is offered), so it
fits by construction rather than by eye. The migration was applied to scratch SQLite databases by the
new tests; the app was not started against the real database this time.

v0.72: **a half-run event can still be dated, and the Display now says whether the room is running
late.**

**The event date is no longer frozen at Not Started.** The date could only be set through Tournament
Settings, and that form is offered only while a tournament is Not Started because its save clears and
rebuilds the whole tournament. So a director who typed the date wrong - or only learned the real date -
once play had begun was stuck: the export printed "not recorded" for exactly the events being played.
The Tournament tab now has its own **Event date** box and **Save date** button beside Export..., shown
whenever a tournament is on the board. It writes that one column and saves; nothing else is touched,
so the bracket, the matches, a running clock and every recorded result are exactly as they were. A
value that isn't a date is refused with the same message the settings form uses, and an empty box
clears the date (the export then says it wasn't recorded). Covered at both statuses, with the
bracket's match/node ids and the in-progress match asserted unchanged after the save.

**A "running late" projection on the Display.** Every match already carried `StartedAtUtc` and
`FinishedAtUtc` and every published round its start, so `Core/Services/TournamentPaceService` needs no
new data and no migration. It measures this event's own average match length (completed matches only;
forfeits and matches stopped within a minute are left out), divides the matches still to play across
the tables for the waves left, and projects a finish. For a Modified Single Elimination round with a
published start it also projects that round's remaining matches against the round's sudden-death time
and reports the difference, so the board can say "running 40 min late" instead of leaving the room to
compare two times itself. The Display shows it as a **PACE** line under the live panel, red when the
round is projecting late; it stays hidden until a match has been played, because with no measured
match there is no honest average to project from. It is a projection, not a claim: the estimate moves
with the clock while nothing finishes. Round Robin and the other formats without a published round
schedule get the average and the finish but never a late figure - there is no published finish to be
late for.

537 tests green (262 Core, 15 Data, 260 App; 11 new), build clean with 0 warnings, version stamps
agree at 0.72. New UI not rendered or clicked this time: the added row measures about 270 px inside
the Tournament tab's fixed 340 px left column, and the PACE line's worst case is roughly 800 px in a
1160 px-wide Display body, so both fit by arithmetic rather than by eye.

v0.71: **the results can leave the app - as a printable page or a spreadsheet - and a tournament now
knows which day it was played.** Until now every result lived only on screen: a league that wants the
final standings for its records, or a room that wants the round sheet on paper, had to retype them.
And the only date a tournament carried was the day it was created, so a sheet printed at the event
would have carried the wrong day.

**Event date.** `Tournament.EventDate` (a real `DateOnly`, one migration), typed on the Tournament
Settings form in the director's own date format and defaulting to today, saved on create and on Save
Settings, and reopened with the tournament. Empty is allowed - an event whose date isn't settled
shouldn't have to invent one - and a value that isn't a date is refused with a message rather than
silently dropped. A tournament created before this (or left empty) exports its creation date and
says so, so a printed sheet never claims a day it doesn't know.

**Export: final results, standings, round table sheet.** **Export...** on the Tournament tab opens a
dialog offering the three sections this tournament actually has, each greyed out with a one-line
reason when it doesn't: **Final results** (every place and prize, only once an elimination bracket
has completed), **Standings** (Round Robin / Ring Game / Chip Tournament - an elimination bracket's
finishing order *is* its results), and **Round table sheet** (the round being played, match by
match, with each match's table and state). The tables are projections of the same services the
panels use (`PrizePayoutService.ComputeFinalResults`, the per-format standings services, the tab's
own sheet rows), so an export cannot disagree with the screen.

Two formats, both written by `Core/Services/TournamentExportService`: a single self-contained **HTML**
page (title, format, game, field size, event date, one section per table, inline print CSS that keeps
sections together and hides the on-screen hint) that opens in the browser for Ctrl+P; and **CSV**, one
file per section named after the chosen file (`...-final-results.csv`, `...-standings.csv`,
`...-round-sheet.csv`) rather than three tables stacked in one file no spreadsheet imports cleanly.
CSV cells are quoted per RFC 4180 and written UTF-8-with-BOM so Excel reads accented names; every
HTML value is escaped, since a player's name is user input.

526 tests green (257 Core, 15 Data, 254 App; 34 new), build clean with 0 warnings, version stamps
agree at 0.71. Checked by rendering the real windows off-screen (the approach from v0.70, since the
machine stays in use): the Settings form shows the Event date field with the saved date, the
Tournament tab's new **Export...** button fits beside Delete/Edit Tournament, and both export-dialog
states render correctly - a running event with results/standings greyed and the sheet ticked, and a
completed one with Final results ticked - with the header carrying "Event date: 8 December 2026". A
real HTML export and a real CSV export were written from the harness and read back: the page has its
styles, sections and print rules, and the CSV is `Place,Entrant,Prize ($)` with `1,Seed1 P,20` and
`3-4,Seed3 P,4` (the tied semifinal losers). The app was then started and closed against the real
database - it migrated cleanly and wrote its startup and exit backups. Not checked: clicking through
the dialog in the live window (the machine was in a call, so the export dialog was never opened by
mouse and the browser was not actually launched from it), and no installer was built.

v0.70: **a walkover, the entry money, a day's backups, and a score that can't be a result.** Four
gaps that each let a real event go wrong in a way it could not recover from. There was no way to
say "this player left" - the only route was to type a fake score, which wrote a result that was
never played into the bracket, the standings and the payout list. The prize pool was computed from
the published fee times the field, but nothing recorded what had actually been collected, so a
comped or unpaid entrant made every prize number on screen quietly wrong. The only backup was the
one taken at startup, so a crash at 6pm lost the whole day, and the restore that recovered it threw
away everything newer. And a Finish accepted any two numbers, so a 51 typed for a race to 5 set the
wrong winner and carried it through every later round.

**Withdrawals/forfeits.** `TournamentEntrant.IsWithdrawn` and `Match.IsForfeit` (one migration with
the fee column), and the Tournament tab's new **Entries & entry fees** panel lists the field with a
**Withdraw** button per entrant. `Core/Services/EntrantWithdrawalService` records every match the
entrant had left as a forfeit to the opponent: `BracketGenerationService.ApplyForfeit` sets a winner
with no scores and then runs the *same* advance a played result does, so a winners-bracket loser
still drops. A withdrawal can need more than one walkover - the drop is a second match they can't
play - so the service sweeps until no unfinished match holds a withdrawn entrant, and the same sweep
runs after every recorded result because an opponent's later win is what materialises the next one.
Round Robin's remaining matches are settled the same way (a win and a loss, no games), and the
sweep completes that format once nothing is left. A withdrawn entrant can't be started, keeps their
place and fee, is refused on a completed tournament, and can be **Reinstated** (recorded forfeits
stay; reopening one puts it back on the board). `ReopenMatch` clears the forfeit flag, so the
correction path works on a walkover too. The box shows "Forfeit - no score" in its footer slot and
the Display board carries a **Forfeit** chip.

**Entry money actually collected.** `TournamentEntrant.EntryFeePaid`, a **Paid** tick per roster row
(saved on the tick, with `EntryFeeSave` so a test can wait for the write), and
`PrizePayoutService.TotalEntryFeesCollected` / `OutstandingEntryFees`. The roster header reads
"$10 of $40 collected · 3 unpaid · 1 withdrawn", and the Prize Payouts summary now says "Entry fees
$40 · $10 collected ($30 outstanding) · ...". The pool itself is still budgeted from the published
fee times the field, so an unpaid or comped entry shows as money to come rather than silently
shrinking the advertised prizes; waitlisted entrants are excluded exactly as they are from the pool.

**Backups through the day.** `Services/BackupSchedule` holds the cadence (every ten minutes, first
copy immediate, a clock that goes backwards simply waits); `App` checks it once a minute and copies
on a background thread without overlapping ticks, takes one more on exit, and the retained copies go
from five to twelve. Startup/migrations/one-copy-at-a-time behaviour is unchanged.

**Score sanity.** `Core/Services/MatchScoreGuard` refuses a tie (one message now, shared with the
bracket service) and a negative score, and asks before recording a score far above the game's range
(15 games for 8/10-Ball, 75 points for 9-Ball, which the APA scores by points) - a prompt, not a
refusal, because a director may be running a longer race than the app assumes. `FinishMatchAsync`
runs both checks before anything is written.

492 tests green (240 Core, 14 Data, 238 App; 35 new), build clean with 0 warnings, version stamps
agree at 0.70. **Visual check without taking the screen:** the machine was in a video call, so
`Pin-AppWindow`'s topmost assertion refused (as it did for v0.69) and focus-stealing would have
dropped the call. Instead a throwaway off-screen harness (the approach NOTES.md documents) hosted the
real `MainWindow` in a real `Application` with the app's own theme dictionaries, seeded a four-player
bracket, ticked one Paid box and withdrew one player, and rendered it with `RenderTargetBitmap`: the
panel shows "$10 of $40 collected · 3 unpaid · 1 withdrawn", four rows with the Paid tick and the
Reinstate/Withdraw buttons, the status line "Alice Anderson withdrawn - 1 match recorded as
forfeit.", the board's forfeited semifinal reading "Forfeit - no score", and the real Display window
carrying the Forfeit chip. That render caught a clipped third line in the fixed-height operator box,
which was moved into the footer slot before shipping. The app was then launched and closed against
the real database: it migrated cleanly (no error window) and wrote two backups, one at startup and
one on exit. Not checked: clicking through the live window (the user was on the call), and no
installer was built.

v0.69: **the round being played is a table sheet on the Tournament tab.** Working a round meant
finding each box in a bracket column (or across a scrollable canvas) to pick its table and start it,
and nothing on the operating tab said which tables were free; v0.66-v0.68 made the table rules sound,
but assigning a whole round was still box-by-box. The Tournament tab now shows a **round table
sheet** under the live-round panel: the live round's unfinished matches in match order (M1, M2... -
the APA printed numbers on a modified board), each with its table picker and **Start**, and above them
a strip of every table marked free, picked (amber) or live (accent) with the players on it, plus a
"7 to play · 1 on a table · 11 tables free" summary. The sheet is built from the same `State.Rounds`
rows the board uses (`RoundTableSheetBuilder`), so a pick or a Start on it is the same pick and Start
as on the match's box, with the same exclusivity and save-on-pick; the round it shows is the live
stage when the format publishes one (`FindLiveRound`) and otherwise the round with a match on a table,
else the first with anything left to play - so every format with rounds gets one, not only the APA
board - and it moves on to the next round as the round finishes. Only unfinished matches are listed,
numbered over the whole round so a finished match leaves its number behind; the strip re-reads on a
pick without rebuilding the rows (so an open picker is not torn down), and each row's table-and-clock
line follows the board's per-second tick. 457 tests green (217 Core, 14 Data, 226 App; 5 new), build
clean with 0 warnings; checked in the running app on **Tri-Cups Fall 2026**: the sheet listed
Tournament Start's 8 unfinished matches M1-M8 with 12 free table chips, picking Table 1 for M1 and
clicking Start there turned that chip live ("Bulls vs Wildcats · live"), the summary to "7 to play ·
1 on a table · 11 tables free" and the row to "Table 1 · 00:00", and after restarting the app the
same row ticked at 00:51 in step with the board's box. The test database was copied aside first and
restored afterwards.

v0.68: **Two copies of the app can no longer write the same `tournaments.db`.** Nothing stopped a second
copy starting - double-clicking the exe again, or launching from a shortcut while the window was
behind something else - and two processes against one SQLite file race each other: SQLite takes one
writer, so the second copy's pick or Finish fails with "database is locked", and work typed into the
window the director isn't looking at looks lost. The app now takes a named mutex at the very start of
`OnStartup`, before the startup backup or migrations, so a second copy never touches the database at
all. When it can't take the lock it finds the running copy's main window, restores it if minimized and
brings it to the front (the Display window is a second top-level window, so the window is found by its
exact title rather than `MainWindowHandle`), then exits with code 0 - no error box, nothing to dismiss.
The lock is taken with `WaitOne(0)` rather than "createdNew", so a mutex left behind by a killed or
crashed copy is reclaimed rather than locking the app out of its own data, and it is released on exit.
452 tests green (217 Core, 14 Data, 221 App; 2 new); build clean with 0 warnings; checked with two real
processes: with the first copy minimized and another app in front, the second copy exited 0, the first
window came back restored and focused, and no extra startup backup was taken - then closing the first
and launching again started normally.

v0.67: **Start and Reopen now use the same table rule as the picker, and a table pick can be released
or moved.** v0.66 made a pick exclusive in the picker, but left two ways round it and no way out of a
pick once made. `Start` still refused only a table another match was *already playing* on, so a table
picked for a scheduled match did not block a second Start; and `Reopen` put a finished match back on
the board holding the table it played on, even when another match had been given that table since it
finished - two unfinished matches on one table. Both now go through
`Core/Services/TableAssignmentService` (the one rule: a table is held by any Scheduled or InProgress
match, a completed one frees it), and Start's refusal names the match holding the table and what to
do about it. On the other side, a pre-round pick can now be given up: **Clear** beside the picker
releases it, so the box goes back to unassigned instead of the table staying held out of every other
box until that match finished. A match that is already running shows its table **as a picker** too,
so a broken table - or a match that has to shift mid-rack - can be moved; the move saves at once,
leaves the running clock and `StartedAtUtc` alone, and returns the old table to the other boxes.
Reopening a match whose table has been picked for another match since releases this match's table
(the box comes back unassigned) rather than blocking a score correction or double-booking. 450 tests
green (217 Core, 14 Data, 219 App; 6 new), build clean with 0 warnings; checked in the running app on
**Tri-Cups Fall 2026** and **test payout**: picking Table 1 then Clear blanked the box, put "Table 1
cleared" on the status line and listed the table again, a reopened match's own picker moved it from
Table 1 to Table 2 ("Recorded 01:28" still readable), and the move was still there after restarting
the app. The test database was copied aside first and restored afterwards.

v0.66: **a table picked on a bracket box before the round starts is saved the moment it is picked,
and one table can no longer be handed to two boxes.** Two faults sat behind one complaint. The pick
only reached the database when Start ran, so reselecting the tournament - which reloads it - threw
the pick away and the box came back blank; and the picker lists excluded only tables held by a match
already *in progress*, so every box was offered every table until someone started. The picker's
`SelectedValue` now binds the row's own `SelectedTableId`, which writes `Match.TableId` and raises
`TablePicked`; `TournamentStateService` answers by re-reading every picker (the table just taken
drops out of the other boxes and stays on the box that took it) and saving through
`TableAssignmentSave` - an awaitable task rather than an `async void` handler, so a test can wait
for the write. Lists are refreshed in place rather than by rebuilding the round's rows, and the
refresh skips the box that is still committing its pick: handing that ComboBox a new `ItemsSource`
inside its own selection change makes it resolve a selection it is in the middle of setting and
write the half-made state back through the binding, which silently undid the pick and left the box
blank. A table counts as held while any Scheduled or InProgress match has it, so a pick made before
the round locks the table for everyone else, and a finished match frees its own. 444 tests green
(217 Core, 14 Data, 213 App), build clean with 0 warnings; checked end-to-end in the running app on
**Tri-Cups Fall 2026**: picking Table 1 on the first box then opened the second box's drop-down on
11 tables (Table 1 gone) and took Table 2, both picks were in `tournaments.db` straight away, and
both were still on the board after switching to another tournament and back
(`screenshots/table-pick-saved-v0.66.png`). In-app help and FUNCTIONS.md say the pick saves on pick
and that tables held by another unfinished match are not offered.

v0.65.2: **the change log no longer mentions the commercial-licensing note.** v0.65.1 removed that
note from the About box, but the v0.30 entry further down still described the modal as shipping it,
so the
record was the last place in the project that read as though a commercial option existed. The two
phrases in that entry - what `AboutInfo` exposes and what the modal was seen to show during the
original end-to-end check - now list the GPL-3.0-or-later line on its own. Nothing else changes:
no code, no behaviour, no test count (439 tests green: 217 Core, 14 Data, 208 App; build clean
with 0 warnings).

v0.65.1: **the About box no longer offers a commercial license.** Its last license line claimed a
separate commercial license for proprietary use was available and named a contact address. There is
no such license - the project is GPL-3.0-or-later, full stop - so the line was wrong, and a work
address has no business shipping in the UI. `AboutInfo.CommercialNote` and its `TextBlock` in
`AboutWindow.xaml` are gone (the license line now carries the spacing that separated them), the
assembly's `Copyright` metadata drops "; commercial licensing available.", and the README's
*Commercial licensing* section is removed; the GPL section above it, which is the real terms, is
untouched. 439 tests green (217 Core, 14 Data, 208 App), build clean with 0 warnings; checked in
the running app: the About modal shows the logo, version, description, copyright, the GPL line, the
project link and the runtime, with no licensing offer (`screenshots/about-v0.65.1.png`).

v0.65: **picking a table on a bracket box now sticks.** A table picked from a match box's drop-down
before the round started left the picker blank, so the match could not be started at all (Start
answers "Assign a table before starting this match."). The picker's binding was not the problem:
the *mouse click on the drop-down's item* was being taken by the bracket. A ComboBox hosts its
drop-down in a popup window of its own, so an item in it is not a visual descendant of the bracket
`ScrollViewer` - `BracketPanZoom.IsInteractiveOrigin` climbed to the drop-down's `PopupRoot` and
stopped, decided the press was on empty board, and captured the mouse for a pan. A captured mouse
delivers its release to the capturer, so the item never saw the mouse-up, the ComboBox discarded the
choice and closed, and the box went back to blank; the same pick made with the arrow keys and Enter
always worked, which is why the drop-down itself looked healthy. The guard now treats a press from
another presentation source (a popup) as that control's, so the pan - and click-to-trace, which
shares the guard - leave it alone. 439 tests green (217 Core, 14 Data, 208 App), build clean with
0 warnings; reproduced and re-checked in the running app on the **Tri-Cups Fall 2026** board
(16 teams, 12 tables, Modified Single Elimination): clicking Table 3 in the drop-down left the
picker blank before the change, and clicking Table 2 after it leaves "Table 2" in the box.

v0.64.1: **the v0.64 build now has a package.** v0.64's code was tagged but never shipped: the
version stamps in `PoolTournamentManager.App.csproj` and `installer/PoolTournamentManager.iss` were
left at 0.63, so the Release workflow stopped at "Check the installer version matches the tag" and
published no setup. Both now read 0.64.1 — the already-pushed v0.64 tag stays where it is — and the
app content is v0.64's: a moved round start takes the later printed rounds with it. 438 tests green
(217 Core, 14 Data, 207 App), build clean with 0 warnings; the cascade was verified live for v0.64
and this build is the same code with the stamps corrected. Also in the tree since v0.64: the
`run-app` UI-test helpers (`Pin-AppWindow`, `Save-AppWindowScreenshot`, `Invoke-AppClick`,
`Wait-AppWindow`), the click guard and the topmost fix — dev tooling, not part of the installed app.

v0.64: **a round start that moves takes the later rounds with it.** A start saved from the schedule
boxes was a change to that one round, so pushing Losers Round 2 back an hour left Final Four and the
Bracket Final reading the times they used to start - and the Display went on announcing sudden-death
times the sheet no longer ran to. A save that moves an existing start now shifts every later printed
round that already has one by the same amount (`RoundScheduleService.ShiftLaterStarts`): a round with
no start yet stays unscheduled, and earlier rounds are untouched, so typing a start for the first
time still schedules just that round. The status line reports the follow-on ("Losers Round 2 now
starts 3/14 4:00 PM - 2 later rounds moved with it."), and `TournamentStateService.RoundScheduleChanged`
re-reads the Display's schedule strip on the save, since a start is not part of the round list it
already watches. 438 tests green (217 Core, 14 Data, 207 App), build clean with 0 warnings; checked
in the running app on an isolated copy of the data (three starts published through the UPCOMING ROUND
STARTS rows, then Losers Round 2 moved from 3:00 PM to 4:00 PM - Final Four and the Bracket Final
followed to 6:00 PM and 8:00 PM). Bundled with this release: the five live-switch walkthrough
screenshots from the previous check, this one's before/after pair, and the Display window's schedule
strip before and after the move beside the tab's saved rows, all under `screenshots/live-switch/`.

v0.63: **the live round follows the matches on the tables, and every round still ahead has its
start on the Tournament tab.** The live round used to be the first printed stage with a match still
to play, so starting a Winners Round 2 match while Losers Round 1 was live (none of its matches on a
table yet) left the panel calling Losers Round 1 - the wrong round, with its sudden-death flags never
reaching the match being played. `FindLiveRound` now takes the stage with a match in progress first
and falls back to sheet order only when nothing is on a table (two stages under way resolve to the
earlier printed one, so the answer can't jump about). Under the live panel, **UPCOMING ROUND
STARTS** lists every round still ahead that has matches left to play, each with its own box and
Save: a start published there lands on that stage's entry and is already waiting when the round
becomes live, instead of waiting for each round to come up. Rows leave the list as rounds play out,
and a row the director is mid-way through typing keeps its text across a board rebuild. 435 tests
green (215 Core, 14 Data, 206 App), build clean with 0 warnings.

v0.62.1: **the live-round panel's Round start row breathes.** The box and Save button sat hard against each
other with the pointer resting on the button in every screenshot, so the S read as clipped; the row
now has a gap either side of the box and a wider button, and the walkthrough screenshots were
taken with the pointer parked away from it. Nothing about what the button does changed. Bundled with
this release: the six-stage walkthrough test (each printed stage made live in turn, its start
published through the panel and checked against that stage's own entry) and the 18 screenshots it
produced under `screenshots/round-starts/`. 429 tests green (211 Core, 14 Data, 204 App), build
clean with 0 warnings.

v0.62: **the live round's start can be published from the Tournament tab, mid-tournament.** The
only way to give a round its official start was the Tournament Settings form, which edits a
tournament only while it is still Not Started - so once play began, a start that was missing, wrong
or moved could not be fixed from the screen the director actually works on. The live-round panel
now carries a **Round start** box and **Save** (Enter works too): the start is written straight to
the live stage's own schedule entry - created if the round never had one - and the countdown, the
sudden-death time, the warning strip and the board's flags all follow from it on both screens.
Clearing the box withdraws the start, putting the panel back to "not published"; unparsable text is
rejected in red beside the box and nothing is saved. While the director is part-way through typing,
a rebuild leaves the box alone. 428 tests green (211 Core, 14 Data, 203 App), build clean with 0
warnings; covered by unit tests and checked in the running app.

v0.61.4: **the Tournament tab flags the live round's unfinished matches too, and both screens share one
live-round clock.** Once a round's normal time limit ran out, only the Display window's bracket put a
**Sudden death** chip on the matches still to play, so the director had to look at the second screen to
know which tables were affected. The operator's own bracket boxes now carry the same chip, pinned
above the box in the row gap, appearing and clearing with the deadline exactly as the Display's do.
Underneath, the duplicate is gone: `LiveRoundMonitor` holds the one `FindLiveRound` call, the one
one-second clock and the projections both view models used to keep twice, and each window hands in its
own board to be flagged - so the two screens cannot disagree about the round, the countdown or the
flags. Display behaviour and its tests are unchanged. 425 tests green (211 Core, 14 Data, 200 App),
build clean with 0 warnings; covered by unit tests and checked in the running app.

v0.61.3: **the live round, its countdown and the ten-minute warning are on the Tournament tab too.**
The deadline only existed on the Display window - the screen across the room - so the director
working from the tournament list and bracket had to look at a second monitor to see how long the
round had left. A live-round panel now sits above the Tournament tab's bracket with the same round
name, published start and sudden-death time, the same `h:mm:ss` countdown, and the same amber
**10-MINUTE WARNING** strip in the last ten minutes; at the deadline the panel turns red. Both
screens work the round out from the matches through the same `RoundScheduleService.FindLiveRound`
call and run on their own one-second clocks, started when the window opens, so they always agree.
The panel hides itself for formats with no round schedule and once every stage has played out; the
sudden-death flags on the boxes remain a Display-only signal. 425 tests green (211 Core, 14 Data,
200 App), build clean with 0 warnings; covered by unit tests and checked in the running app.

v0.61.2: **a ten-minute warning banner runs before sudden death.** The live-round panel alone left
the room to notice the deadline only once it had passed. Through the last ten minutes of the round's
normal time limit, an amber strip under the panel now reads **10-MINUTE WARNING** with a live
"sudden death in 9:42" on the right. It never appears before the round's official start - so a limit
shorter than ten minutes cannot warn early - and it hands over to the red SUDDEN DEATH panel at
zero. Warning and warning-text brushes added to all eight palettes, so the banner themes with the
rest of the window. 423 tests green (211 Core, 14 Data, 198 App), build clean with 0 warnings;
covered by unit tests, not yet viewed in the running app.

v0.61.1: **a round that has not started yet reads as waiting, not counting down.** The Display's
live-round panel computed its countdown from the published start plus the normal time limit, so a
round scheduled for later in the day opened on a countdown (5:10:43 and falling) to a deadline that
was not running yet - and would have read as late rather than not started. It now says **Waiting for
start**, with the official start underneath, until that start arrives; from the start on it counts
down and turns red at zero exactly as before. Checked in the running app against a real Modified
Single Elimination bracket with its round start published: a 9:00 AM start read "Waiting for start"
on a neutral panel; a start 30 minutes old showed 3:12:10 "until sudden death"; a start 4 hours old
turned the panel and countdown red with SUDDEN DEATH / "time limit reached" and flagged all four
unfinished round-1 boxes (matches 1, 3, 5, 7) while later rounds stayed unflagged. 421 tests green
(211 Core, 14 Data, 196 App), build clean with 0 warnings.

v0.61: **the Display window names the round that is live and counts down its sudden-death time.**
Modified Single Elimination is played by round, and the board now works out which printed stage is
being played from the matches themselves: the first stage with a match still to play (or not yet
decided), because a round cannot start until the round before it has finished. The Display window
shows that round above the schedule with its official start, its sudden-death time and a live
`h:mm:ss` countdown, which turns red the moment the round's normal time limit runs out - and from
then every match in the round that is still unfinished carries a **Sudden death** flag on its bracket
box, so a glance at the board shows which tables are under sudden death. The countdown runs on the
Display window's own one-second clock, started when the window opens and stopped when it closes; the
round itself is derived, never stored, so starting or finishing a match moves it on with no extra
button. 419 tests green (211 Core, 14 Data, 194 App), build clean with 0 warnings.

v0.60.1: **picking the APA team format turns sudden death on.** The published limit was only
prefilled when the *game* changed, so a brand-new 8-Ball tournament created straight into Modified
Single Elimination carried a blank limit - sudden death silently off - until the director noticed the
field. The format picker now prefills it too, and a limit that still reads another game's APA default
is swapped when the game changes (a custom limit is kept); 10-Ball, which the APA publishes no limit
for, is left alone. The round-status helper (`RoundTimeStatus`/`StatusAt`) was never consumed by the
UI, so it was replaced by the tested `PrefillSuddenDeathText` rather than left as dead API. Checked in
the running app: 8-Ball + Modified Single Elimination shows 225 in the box with all six stages listed,
starts of 9:00 AM and 1:00 PM preview their sudden death at 12:45 PM and 4:45 PM, and the Display
window's Round Schedule strip shows the same two times. 408 tests green (204 Core, 14 Data, 190 App),
build clean with 0 warnings.

v0.60: **APA team tournaments can be scheduled by round, with a sudden-death time.** A team
tournament is run by round, not by match, so Modified Single Elimination now publishes an official
start time for each of its six printed stages (Tournament Start, Losers Round 1, Winners Round 2,
Losers Round 2, Final Four, Bracket Final) on the Tournament Settings tab. A round's normal time
limit - prefilled from the APA's published limits for the game, 3 h 45 m for 8-Ball and 3 h for
9-Ball, or any time the director publishes for the event - gives that round's sudden-death time,
shown live beside each start and, read-only, on the Display window above Now Playing. That deadline
is what the APA's sudden-death scoring rules hang off; the rules themselves are still applied at the
table, since the app records a match's final score rather than its racks. 402 tests green (198 Core,
14 Data, 190 App), build clean with 0 warnings.

v0.59.2: **the closed-up board keeps each band's name.** With **Unfinished only** ticked, the
"Winners Bracket" / "Losers Bracket" heading vanished once the round it hangs over had finished - the
close-up mapped the heading's old left edge through the column gaps, anything left of the first
surviving column takes that column's whole shift, and a heading two columns back landed at a negative
x and was clipped away. A section heading now moves onto the first surviving column at or after its
own, so it keeps labelling its band however much of that band has played out. Checked in the running
app on the live 32-entrant `test live` board, where the heading returns over WB Round 3 with the
opening two rounds in the books, and in both bands' views. 388 tests green (188 Core, 14 Data,
186 App), build clean with 0 warnings.

v0.59.1: **the Release workflow builds again.** Every tag from v0.55.4 on ran green through build and
tests and then failed at "Check the installer version matches the tag", so no release was published for
any of them. The cause was drift, not the workflow: the app version is bumped in the .csproj and the
installer keeps its own `#define MyAppVersion`, and that define had not moved since v0.55.3, so every
later tag was compared against 0.55.3 and thrown out. The .iss is now bumped with the app, and
`VersioningTests.TheInstallerVersion_MatchesTheAppVersion` reads both files and fails the suite when
they disagree - so the next forgotten installer bump goes red on the commit, in CI and in the release
job's own test step, instead of at the version check after a tag has been cut. 387 tests green.

v0.59 complete: **the boards close up vertically as well.** v0.58 pulled the finished columns out but
left the rows those matches filled, so a late-stage board still opened partway down a page of empty
space. `HideCompleted` now measures those rows before it drops the boxes (`EmptyBands`): each finished
box's span, minus every surviving box it overlaps, is a stretch the board no longer needs, and the
merged bands are removed from everything below them by a monotone y-map - boxes, both ends of every
connector, headings and section labels. Only space a finished match actually filled comes out: the
layout's own row gap and the gap between the two bands stay, and a row that is still played in one
column keeps its height, so nothing is squashed and the remaining matches keep their order and their
spacing. Same pass as the columns, so the to-play view and both band views all end up in the
top-left corner.

`HidingFinishedMatches_ClosesUpTheColumnsAndRowsThatAreDone` now checks both axes: the topmost
survivor sits at the board's original top, every match keeps its index in the row order, no two rows
merge, width and height both shrink, and every segment stays inside the canvas. 386 tests green,
build clean with 0 warnings.

v0.58 complete: **the to-play and band views shrink to what is left.** The unfinished-only view no
longer keeps the space of a round it has emptied: `BracketLayout.CompactColumns` (run at the end of
`HideCompleted`) drops the heading of a round whose matches have all finished, slides the remaining
columns up against the ones before, scales the lanes and drop corridors with the gaps they live in,
and trims the canvas - so a 32-entrant board late in the day is a few columns wide instead of the
full board with holes in it. Rows are untouched: a match still to play keeps the row it will be
played in. The same pass runs inside the winners/losers band views, which is how they stay tight when
the unfinished toggle is on as well.

The x-mapping is piecewise linear over anchors at both edges of every surviving column, so boxes and
headings land exactly on their new left edge while anything in the gap between two columns
(lane runs, drop corridors) is interpolated. A heading survives only over a column that still holds a
match of its own side, and a band with nothing left takes its section name with it. The layout now
carries the builder's `ColumnStride` so the filter and the builder agree on where the columns are.
`HidingFinishedMatches_ClosesUpTheColumnsThatAreDone` checks the whole thing on a part-played
8-entrant board: Y untouched, columns consecutive from the left margin, width shrunk, every segment
inside the canvas, no heading left over an empty column. 386 tests green, build clean with 0 warnings.

v0.57.1: **the "Losers Bracket" heading moved over the band it names.** It sat at the board's left
margin, which since v0.55.7 is under the tournament-start column rather than over the losers first
round, so the band's own name appeared to label the winners side. It is now anchored to the losers
band's first column and spans the band, mirroring the winners heading (which starts above round 2 for
the same reason). `DoubleElimination_PutsLosersBracketUnderTheWinnersBracket_JoinedByDropLines` now
asserts the heading begins at the band's own leftmost column. 386 tests green, build clean.

v0.57 complete: **band views - the bracket read one side at a time.** The bracket toolbar's new
**View** picker (Tournament tab and Display window) offers *Whole bracket*, *Winners bracket* and
*Losers bracket* on a double-elimination board. The unfinished-only toggle from v0.56 sits beside it
and stacks with it.

A band view is a filter over the finished layout, like the to-play view: `BracketLayout.ShowSide`
drops the other band's boxes, its round headings and every line that touched them, then slides what
is left into the top-left corner and shrinks the canvas to it. That last part matters - the losers
band sits below the whole winners side and a column or so in, so without the slide the view opened on
empty canvas with the band a scroll away (which is exactly what the first attempt did). The Grand
Final is excluded from both bands: it is where the two meet, it sits level with the winners final
rather than in either band's rows, and sliding a losers view to its own top pushed it off the canvas.
The picker only appears when there is a band to choose - a single-elimination board has one.

Boxes and headings now carry a `BracketSide`, which is what the filter keys off; `LeftPad`/`TopPad`
became public so the slide and the extent maths agree with the builder. Tests:
`BracketViewTests` covers the losers band (kept, slid to the corner, headings follow, no dangling
lines), the winners band, the whole-bracket view being a no-op, and the two filters stacking. Verified
on the 32-entrant `Double Elim 32` board through the harness (whole 62 boxes 3232x2784 / winners 31
boxes 1592x1406 / losers 30 boxes 2576x1320, all starting at 24,42) and in the running app on the
`test live` board. 386 tests green (188 Core, 14 Data, 184 App), build clean with 0 warnings.

v0.56 complete: **an unfinished-only view of the bracket.** A checkbox in the bracket toolbar (and in
the Display window's) hides every match that has already finished, leaving the ones being played now
and the ones still to come - the to-play view a room actually needs once the first rounds are in the
books and the interesting matches are scattered across a 32-entrant board.

It is a filter over the finished layout rather than a second layout: `BracketLayout.HideCompleted()`
drops the completed boxes and any connector that touched one, so what is left keeps the exact
positions it holds on the full board and the view still reads as the bracket's shape instead of a
list. The round headers and section labels stay, because they are what says where each remaining box
sits in the flow, and the canvas keeps its extent so toggling does not move anything under the
pointer. Both view-models apply it after building (and re-apply it on every rebuild), so a match that
finishes disappears from the view the moment its score is reported.

`HidingFinishedMatches_LeavesTheOnesStillToPlayWhereTheySit` covers it on a part-played 8-entrant
double-elimination board: the finished round-1 and losers-round-1 boxes go, the eight remaining
matches (including the two semis in progress) stay at their recorded coordinates, no connector is left
hanging off a hidden box, and the headings survive. Checked in the running app on the in-progress
`test live` bracket: with the box ticked, one match on Table 5 remains in its original column and
nothing else is drawn. 382 tests green (188 Core, 14 Data, 180 App), build clean with 0 warnings.

v0.55.7 complete: **the losers bracket starts under the winners side, not under the tournament start.**
LB Round 1 receives the tournament start's losers, so it used to be laid out in that same column - a
box of the losers bracket sitting under a round that belongs to neither side. It is round 2 of the
event, though, so the band now starts one column right: LB Round 1 lines up under the winners side's
first round ("WB Round 2" / "Winners Round 2"), and every later losers round is a column further right
from there, since the columns still have to increase strictly.

The band can now run a column past the winners final, so the Grand Final is placed one column right of
whichever band runs furthest instead of one past the winners columns - it stays the last match on the
board, and the hand-off out of the losers final still climbs rightwards into it rather than reaching
back left. That meant working the losers columns out before the grand final is placed; both bands are
now measured first, and the drop-source map they need is already available at that point.

`LosersRoundOne_LinesUpUnderTheWinnersSidesFirstRound` is a theory over both formats: the losers
side's first round sits exactly one column right of the Tournament Start header and in the same column
as the winners side's first round. The older "the grand final is the rightmost column" assertion in
the DE layout test still holds unchanged, and the lane guards still hold because a drop is now routed
to a target one column right of its source, which the same corridor-and-hook path already covered.
Checked in the offscreen harness at 8 and 16 entrants for both formats, where the band's columns land
under the winners side's first round, the winners final and the later losers rounds in turn. 381 tests
green (188 Core, 14 Data, 179 App), build clean with 0 warnings.

v0.55.6 complete: **a loss leaves a box from its underside, a win from its right edge.** Until now
every connector left a box from the middle of its right edge, so a drop into the losers bracket and
a winner moving on started from the same point and the two flows were only distinguishable by dash
pattern (and, with the trace dimmed, not even that). They now leave by different sides: a win keeps
its right-edge exit and arrives at the next box's left edge, while a loss leaves the **bottom centre**
of the box it was lost in and joins the box the loser drops into at that box's **left edge**.

The drop had to be re-routed to get there, and re-routed so it never crosses a box: out of the
underside into the row gap, across to a lane of its own beside that column, down it, then - for a
box more than one column away - across the clear corridor between the bands before hooking in over
the target's own row gap and down its left side. Each drop keeps its own lane the whole way, so four
round-1 losers are still four parallel runs rather than one rail with taps; the first version of
this shared a single arrival lane down the left of the losers band and read as a border, which is
why the hop above the target's row replaced it. The left padding also grew from 10 to 24px so the
first column has room for that arrival strip instead of drawing it along the canvas edge.

The lane guard was restated around the new geometry rather than loosened: drops keep to the near
half of the column gap (in front of the elbow riser) and hand-offs to the far half, one lane per box
fed, nested top to bottom, and every feeder's line must still be unbroken from the box it left - now
from its underside instead of its right edge. The geometry tests read the lane back from where the
line left the source box, and `AssertEntersTop` became `AssertLeavesBottom` + `AssertEntersLeft`.
Checked on the offscreen harness at 8 and 16 entrants for both formats. 379 tests green (188 Core,
14 Data, 177 App), build clean with 0 warnings.

v0.55.5 complete: **round 1 is the tournament start, not a winners round.** On the two-band boards the
opening column was headed "WB Round 1" (Double Elimination) or "Winners Round 1" (Modified Single
Elimination) and sat under the **Winners Bracket** heading, which read as though everyone in it were
already on the winners side. Everybody in the field plays round 1 - only what comes out of it puts a
player on either side - so the column is now headed **Tournament Start**, and the **Winners Bracket**
heading begins above round 2, the first round that really is a winners-side round ("WB Round 2" /
"Winners Round 2"). Single Elimination keeps its Round 1/Semifinals/Final names, since it has no sides
to be neutral towards, and the losers band is unchanged: its first round is already round 2 of the
event.

The heading move is in the layout rather than the title alone, which is the part that was actually
misleading: the winners label used to start at the board's left edge, so the tournament-start column
was boxed in as part of the winners bracket whatever its heading said. It now starts one column in
and spans the columns that belong to that side.

`EliminationBracket_OpensWithTheTournamentStart_AndTheWinnersHeadingStartsAtRoundTwo` is a theory
over both formats: round 1 is titled Tournament Start, round 2 is the side's own round 2, the board
carries a Tournament Start heading, and the Winners Bracket label starts to the right of the opening
column. Checked on the running app's DE Reopen board and in the offscreen harness at 16 entrants for
both formats. 379 tests green (188 Core, 14 Data, 177 App), build clean with 0 warnings.

v0.55.4 complete: **the losers bracket is joined from beginning to end.** Every losers round was
laid out to the right of the one before it, but nothing was ever drawn between them: the band called
`LayoutSide` with `connectToPrevious: false` so that its first round could be aligned to the boxes
dropping into it without drawing solid lines out of winners boxes - and that flag switched off the
band's own round-to-round connectors too. LB Round 1 floated on its own, and LB Final only ever
received the dashed drops and the hand-off, which is the gap reported on the DE board.

The flag is now `connectFromRound`, which separates the two jobs: the mirrored losers band is still
laid out against its drop sources for shape, but connects from round index 1 onward, so LB Round 1 ->
LB Round 2 -> LB Round 3 -> LB Final carry the same solid progression the winners side uses. Drops
into the band and the hand-off out of it stay dashed, and the new segments are inside the traced
graph, so clicking a losers box now lights the whole consolation path rather than the boxes alone.

`DoubleElimination_JoinsEveryLosersRoundToTheNext_SoTheBandReadsBeginningToEnd` builds an 8-entrant
board with four losers rounds and asserts that every box with a round after it has exactly one solid
exit, that every later-round box is drawn into, and that the last round's only exit is still the
dashed hand-off. Checked on the running app's DE Reopen board (LB Round 1 -> LB Final drawn, and lit
when the box is traced) and in the offscreen harness at 16 and 32 entrants, where the four- and
five-round bands now read left to right. 377 tests green (188 Core, 14 Data, 175 App), build clean
with 0 warnings.

v0.55.3 complete: **the trace dim is checked by arithmetic instead of by a range.** The v0.55.2 guard
asserted "light schemes dim at 0.45+, dark schemes at 0.40 or less" - bounds that said nothing about
whether the name on a dimmed box can actually be read. It now computes the thing that matters: the
off-path name is `TextPrimaryBrush` composited over `CardBackgroundBrush` at that palette's own
`BracketDimOpacity` (plain source-over in sRGB, which is what a uniform `Opacity` does), and that
blended colour has to clear 3:1 against the card.

Running the arithmetic showed the ranges had been hiding real failures at 0.35: BCA measured only
2.10:1, USA Pool League 2.81, Dark 2.74 and Slate 2.70 - all below the bar the on-screen tuning had
been assumed to meet - and APA sat exactly on it at 3.00. Each palette's value is now the smallest dim
that clears 3:1 with a little headroom (target 3.10), which means the dark schemes no longer share one
number either: how far a scheme can fade depends on how far apart its own text and card colours
already are.

| scheme | was | now | computed |
| --- | --- | --- | --- |
| Slate | 0.35 | 0.40 | 2.70 -> 3.11 |
| Dark | 0.35 | 0.40 | 2.74 -> 3.16 |
| USA Pool League | 0.35 | 0.39 | 2.81 -> 3.16 |
| Nineball Tour | 0.35 | 0.36 | 3.09 -> 3.18 |
| BCA Classic | 0.35 | 0.56 | 2.10 -> 3.13 |
| Light | 0.50 | 0.50 | 3.31 |
| APA League | 0.50 | 0.51 | 3.00 -> 3.11 |
| TAP League | 0.50 | 0.50 | 3.26 |

All eight were then measured in the running app on the DE board, each with the scheme confirmed by a
header-colour probe rather than assumed: Slate 3.10:1, Dark 3.11, USA Pool League 3.11, Nineball Tour
3.07, BCA Classic 3.20, Light 3.32, APA League 3.14, TAP League 3.32. The guard was checked in both
directions: Slate at 0.30 fails with "leaves the name at only 2.36:1 against the card (needs 3:1)",
and at 0.40 it passes. Connector values are unchanged and still only have their keys guarded. 376
tests green (188 Core, 14 Data, 174 App), build clean with 0 warnings.

v0.55.2 complete: **the trace dim is per palette, so the Light scheme reads as well as Slate.** The
single 0.35 from v0.55.1 is right for a dark card and wrong for a white one, and the reason is the
direction of the blend: dimming pulls text *towards* the card behind it, so on a dark card the text
and the card fade together while on a white card the same 0.35 drags dark text up towards white and
loses far more contrast. Measured on the same DE board region, off-path name text goes full strength
16.5:1 -> 2.18:1 on Light at 0.35, but 16.5:1 -> 3.32:1 at 0.50; Slate is unchanged at 10.9:1 ->
2.71:1. The light scheme now reads slightly better than the dark one rather than worse.

Each `Palette.*.xaml` carries `BracketDimOpacity` and `BracketDimLineOpacity` as `sys:Double`
resources - 0.50 / 0.22 for the light schemes (Light, APA, TAP) and 0.35 / 0.12 for the dark ones
(Dark, Slate, USA Pool League, BCA, Nineball Tour) - and the two box templates plus the connector
template take them as `{DynamicResource ...}` inside their existing `IsDimmed` DataTrigger, so a
scheme switch repaints a traced board with no restart. The connectors move with the boxes instead of
staying at a fixed 0.12: on a white page an off-path dash at 0.12 was effectively gone.

Checked in the running app by tracing the same match on the DE board in both appearances, switching
schemes with the trace held: Light's off-path names are plainly readable (the sibling box's two
names and "Finished in 00:17" all legible, its off-path drop visible but clearly secondary), Slate's
dimming is what it was, and the traced box and its path are untouched in both (on-path text 16.5:1
and 10.9:1 before and after). 376 tests green (188 Core, 14 Data, 174 App - one new palette guard
that fails if a scheme omits either key or dims a light palette too hard), build clean with 0
warnings.

v0.55.1 complete: **the trace dim is lighter, so the rest of the board stays readable.** Off-path
match boxes fade to 0.35 instead of 0.25, in the shared `BracketBoxTemplate` (both boards) and in
the operator's `EditableBracketBoxTemplate`. At 0.25 the names on the other matches were too faint
to read, so a director could not work them while one match was traced; 0.35 keeps them plainly
legible while the path still reads at a glance. The connectors keep their 0.12 ghost - the text is
what has to stay readable, and leaving the lines fainter keeps the traced route the strong line.

Checked in the running app on the DE Reopen board at 1400x900, same region before and after: the
traced match's off-path sibling lifts from peak luminance 68 to 105, while the clicked box's
on-path rows are byte-identical (peak 169 both ways), so only the off-path boxes changed. 375 tests
green (188 Core, 14 Data, 173 App), build clean with 0 warnings.

v0.55 complete: **the bracket is traceable by click.** Clicking a match on either board (the
operator tab or the Display window) rings it and dims everything off its path, leaving lit the two
matches that fed it, the winner's route on towards the final, and the loser's dashed drop through
the consolation bracket. Clicking it again - or the empty canvas - shows the whole board.

The path is **directional**, walked forwards and backwards separately from the clicked match rather
than as one undirected component: an undirected walk would also light the sibling match that feeds
the same later round, which is a different entrant's route. Those siblings are checked to stay dim
(`TracingAFirstRoundMatch_ShowsOnlyItsOwnRun_NotTheWholeBracket`).

Two implementation notes worth keeping: connectors now carry the ids of the two matches they join
(`AddSegment`), because once a fan of lanes shares a gap the geometry alone cannot say which link a
line belongs to; and the click is read from the bracket ScrollViewer's *preview* press/release,
because drag-to-pan captures the mouse on that ScrollViewer and a captured release never reaches
the box that was pressed. A press in a score box is left to the score box, and a release that has
travelled more than 4px is treated as a pan, not a click.

Checked: 371 tests green (188 Core, 14 Data, 173 App) - 5 trace tests over the 8-entrant double-
elimination shape (feeders and both flows lit, siblings dim, segments dimmed exactly when either end
is off the path, clearing, a stale selection) and 4 click-gesture tests on an STA thread (click
selects, drag doesn't, a score box keeps its own click, empty canvas clears). Rendered the DE16 and
DE32 Display windows with a mid-bracket match traced: 19 of 30 boxes and 78 of 109 segments dimmed
at 16, 48 of 62 boxes and 185 of 227 segments at 32, with the clicked match ringed and both flows
running clearly. Build clean with 0 warnings.

v0.54.8 complete: **the dashes are now fitted to the segment, and the final styling is in.** Two
things landed together, because they are the same decision seen at two scales:

- The projector dash is `10 6` with `StrokeDashCap="Round"` (15px on, 9px off at 100%). Rendered
alongside the previous `8 5` at the real 25% fit on a 32-entrant board, its gaps survive being seen
from across a room, where the finer pattern read as a textured line. Round caps stop each dash
thinning out as the board shrinks.
- The dash array is no longer a fixed `StrokeDashArray` in the Style. `BracketDashConverter` fits it
to the segment, because any stub shorter than one coarse dash - the 11px drop into a box's top, the
10px step out of a box into its lane - was covered end to end and drew as a solid tick. Those now
get one dash and a gap proportioned to their own length, so they start solid and end in a visible
hole at the box. Long runs keep the coarse pattern.

Checked on the fitted DE16 (50%) and DE32 (25%) boards plus a 4x and 8x crop of a drop entering a
losers box, where the stub now reads dash-then-gap instead of one solid nub. Build clean with 0
warnings, 366 tests green (188 Core, 14 Data, 164 App) - six of them new in
`BracketDashConverterTests`.

v0.54.7 complete: **the dashed loser lines hold up at 25% fit.** The first pattern (6px on, 4.5px off)
read as dashes at 50% but dissolved into a solid hairline when a 32-entrant board was fitted to 25%,
because the whole board scales with the zoom. The dash is now 12px on / 7.5px off at 100% (an `8 5`
dash array on the 1.5px stroke), which still leaves ~3px of dash and ~2px of gap on screen at 25% -
coarse up close, but it is the *fitted* view that has to work. A heavier dashed stroke (1.75px) was
tried first: it read well at 25% but made the loser paths visually heavier than the solid winners
tree, so the dashes keep the same weight as the solid lines and only the pattern separates the two
flows. Rendered double elimination at 16 (50%) and 32 (25%) again to compare: the dashed runs are
cleanly broken at both zooms, with the solid progression still the stronger line. Build clean with 0
warnings, 360 tests green (188 Core, 14 Data, 158 App).

v0.54.6 complete: **the bracket draws two line styles.** Winners progression is solid; every
place-through line is dashed - the drop from a match whose loser plays on, and the consolation
winner's hand-off into a semifinal or grand final. Fitted to a screen a 32-entrant board is 2548x2784
shrunk to 25%, where every line is under a pixel wide, so a field of identical lines reads as noise;
with the dashes the solid tree and the dashed place-through runs separate at any zoom, and the lanes
added in 0.54.3-0.54.5 finally show which flow each one carries. The style rides on
`BracketConnectorViewModel.IsDashed`, set by the layout builder (round chains solid, every
`AddCrossLink` segment dashed) and applied by the shared `BracketConnectorTemplate` through a
DataTrigger on `StrokeDashArray` (4 3 in multiples of the 1.5px stroke, so ~6px on / 4.5px off at
100%), with the brush and thickness kept as Style setters so the trigger can win. Both windows share
that template, so the Tournament tab and the Display window match. Tests: the double-elimination
layout test asserts a round-1 box has one solid exit (its winner) and one dashed exit (its loser),
that every segment of the drop down its lane is dashed, and that the consolation hand-off is dashed -
360 total (188 Core, 14 Data, 158 App), build clean with 0 warnings. Rendered double elimination at
8, 16 and 32 entrants off a throwaway database: the dashes read crisply at 50% fit (16 entrants) and
as light dotted runs at 25% (32), which is exactly the separation wanted.

v0.54.5 complete: **the lane rules became a regression check over every bracket size.**
`Lanes_NeverCoincide_AndEveryFeederJoinsItsTargetsLane` runs all eight double- and
modified-elimination sizes (4-32 entrants) and, on each real board, walks every cross-side link back
from the box it fills: one lane per box fed and never one lane shared by two boxes, drop lanes in the
near half of the gap and hand-offs beyond the elbow riser, lanes nesting top to bottom (the topmost
target owns the lane nearest its column), and an unbroken line from the match to the lane - including
the corridor hop a wide bracket makes. Writing it turned up a real defect: at 16 and 32 entrants
(double elimination) the losers final and the grand final's second feeder both ran up lane x=1936,
because lanes were numbered per source column while a corridor hop puts its lane beside its
*target's* column, where another column's lane already ran. Lanes are now numbered per gap and
family, over every link that ends in that gap, so two boxes can never be fed from the same lane. Also
worth recording: the corridor route is not dead code after all - double elimination at 16 and 32
entrants reaches it, so those boards do carry one horizontal run wider than a single column gap.
360 tests total (188 Core, 14 Data, 158 App), build clean with 0 warnings.

v0.54.4 complete: **each consolation box gets its own drop lane.** Round 1's eight losers were all
drawn down one channel beside the first column, so the board showed eight drops and four consolation
boxes but no way to tell which match filled which box. Drops now get the same treatment as the
hand-offs: within a fan, every box a fan feeds owns a lane of its own, the topmost target taking the
lane nearest the column, so the lanes nest instead of crossing and each drop's stub lands on its
target's lane. The two families of lanes keep to separate strips of the column gap - drops in the
near half (10-40px, in front of the elbow riser), losers hand-offs in the far half (54-90px) - so a
drop never crosses the riser or a hand-off. A fan still spreads to fit its own count: four boxes get
lanes 10px apart, a bigger fan tightens only as much as it must. Tests:
`ModifiedSixteen_GivesEachConsolationBoxItsOwnDropLane` walks each line back from the box it enters
and asserts the four consolation boxes own four distinct lanes, each inside the near half, with every
one of the eight round-1 drops joining its own target's lane - 352 total (188 Core, 14 Data, 150 App),
build clean with 0 warnings. Confirmed by re-rendering the board at 100%: four parallel runs with four
separate taps, and the hand-off lanes beside them unchanged.

v0.54.3 complete: **each consolation winner has its own line into its semifinal.** On the 16-entrant
modified board all four losers-bracket winners were drawn onto one shared channel and one corridor bar
under the winners band, so the four hand-offs merged into a single rail with taps - correct, but you
could not tell which consolation box fed which semifinal. `BracketLayoutBuilder` now gives every
cross-side link leaving a column a lane of its own, numbered in vertical order with the topmost feeder
innermost, so a fan of them nests instead of crossing; each link runs straight to the target's own
row gap instead of detouring across the corridor, so that bar under the winners band is gone (a
four-column board drops from 112 to 104 line segments and no horizontal is longer than one column
gap). A fan's lanes are spread across the column gap to fit it - 12px apart for four - so the gap
widened from 68 to 96px. Same-column drops keep the single channel on purpose: two losers converging
on one consolation box should still read as the usual "V". Tests:
`ModifiedSixteen_GivesEachConsolationHandOffItsOwnLane` builds a real 16-entrant board and asserts the
four hand-offs leave their boxes into four different lanes and each arrives at its own semifinal's
underside - 351 total (188 Core, 14 Data, 149 App), build clean with 0 warnings. Confirmed by
re-rendering the Display window offscreen on a throwaway database at 100%: four separate verticals,
each stepping into a different semifinal (21, 22, 23, 24).

v0.54.2 complete: **the losers bracket is drawn as part of one board.** The losers side sat in a
column stack of its own to the left of round 1, running outward, with nothing joining it to the
winners bracket that feeds it - so it read as a second, detached bracket. `BracketLayoutBuilder` now
lays the board out the way it is printed: the winners bracket (with the final stage trailing it) is
the top band, round 1 at its left, and the losers bracket is the bottom band running the same way,
each round under the winners round whose losers drop into it. The drop lines are drawn too - every
match whose loser plays on now has a line falling into the top of the box it feeds - and so is the
losers side's hand-off back into the final stage: a consolation winner climbs into its semifinal's
underside (Modified Single Elimination), or the losers champion into the grand final (Double
Elimination). Those links are read off the bracket graph itself (`MatchRowViewModel.NodeId` /
`WinnerFeedsNodeId` / `LoserFeedsNodeId`), not guessed from round counts, so every field size and pod
count is covered by the same code. Each one is routed out of the feeder's edge, down the channel
beside its column, across the clear corridor between the two bands and into the target's own row gap,
so no leg crosses a match box however far apart the two columns are. Single elimination has no losers
side and is unchanged; the round-robin/ring/chip boards never used this layout. Tests:
`BracketLayoutBuilderTests` rewritten around the two-band board, plus `BracketLayoutRealBracketTests`
- 10 cases over real generated brackets (double elimination 4/8/16/32, modified 8/16/24/32, single
8/16) asserting that every drop is drawn into the box it feeds, that the losers band sits below every
winners box, that no connector runs through a box and that no two boxes overlap - 350 total (188
Core, 14 Data, 148 App), build clean with 0 warnings. Verified by the suites; not yet viewed on
screen.

v0.54.1 complete: **the bracket reads as one tree.** The Final Four and Bracket Final columns were laid
out as a chain of their own, so they started at the top of the canvas instead of lining up with the
winners bracket and had no connector lines at all - a detached block beside the bracket. `BracketLayout`
now feeds the final stage from the winners side's last column: each semifinal sits level with the
round-2 box its winner comes from, the bracket final is centred between its two semifinals, and the
elbows join them, so a pod's ladder runs unbroken from round 1 to its bracket final on both the
Tournament tab and the Display window. Connectors between level boxes (a round that takes one player
per box) are now a single straight line instead of a three-segment elbow with a zero-length riser.
Tests: the Modified Single Elimination layout test asserts the semifinals are level with round 2 and
joined by connectors, the final is centred between the semifinals, and no zero-length segments are
drawn - 340 total (188 Core, 14 Data, 138 App), build clean with 0 warnings. Confirmed on screen on a
throwaway 16-entrant board (58% fitted and 100%): 21-24 sit level with 13-16 and 25/26 are centred on
21-22 and 23-24, with lines into each.

v0.54 complete: **the match number travels with the table.** The numbered board was only readable on
the bracket, so calling a match out meant hunting for the box. The Display window's "Now Playing"
cards now name the match above the players ("Match 12"), and a running match's box on the Tournament
tab shows the table next to its clock - number, table and clock on one card - so a director can say
"Match 12, Table 3" from either screen. Both read the number the board already prints
(`MatchRowViewModel.ApaMatchNumber`): the Now Playing row is built from the state's own row (a fresh
row would have carried no number), and the table label comes from the match's assignment. Formats
with no numbered board show the table and players only. Tests: `NowPlayingAndTheRunningBox_
NameTheMatchByItsNumber` (number 5 started on Table 3 reads "Match 5", a free table has no number,
and the running box names Table 3) and `FormatsWithoutANumberedBoard_ShowNoMatchNumber` - 340 total
(188 Core, 14 Data, 138 App), build clean with 0 warnings. Docs: FUNCTIONS §2 and §8, README and the
in-app help. Also confirmed on screen (v0.53, throwaway 16-entrant board at 100% and fitted): round 1
runs 1-8 with the second grouping starting at 5, consolation 9-12, winners round 2 13-16 each naming
a different drop (17-20), final four 21-24 and bracket final 25-26 - every number 1-26 once.

v0.53 complete: **a modified board is numbered as one bracket.** v0.52 told the two groupings apart
with a "B1"/"B2" badge prefix, which isn't how the board is read - the field is one bracket, so the
numbers should run straight through it. `ApaMatchNumber` now numbers every box across the whole field
in the printed board's round order (round 1, the round-1 losers, round 2, the crossed drops, the
semifinals, the bracket final): an 8-entrant field still reads exactly like the APA sheet (1-13) and a
16-entrant field runs 1-26 - the second grouping's round 1 starts at 5 - so no two boxes share a
number. The pod-prefix helper (`ApaPodCount`/`ApaPodIndex`, `ApaMatchLabel`) is gone, the badges bind
the number again, and the "Loser to ..." line names the plain destination number. Tests:
`ApaMatchNumbers_ContinueAcrossGroupingsAndAreNullForOtherFormats` (16 entrants: lanes 5-8 are the
second grouping's round 1, the bracket final is 26, and every number 1-26 is used exactly once) and
`MultiGroupingBoard_IsNumberedAsOneBracket` (round 1 reads 1-8 with "Loser to 9"..."Loser to 12", and
round 2's four drops point at four different boxes) - 338 total (188 Core, 14 Data, 136 App), build
clean with 0 warnings. Docs: FUNCTIONS.md, README and the in-app help now say the field is numbered as
one bracket. Checked through the tests and the view-model the cards bind to; the 16-entrant board was
not re-opened on screen after this change.

v0.52 complete: **a multi-grouping modified board now names its grouping.** With 16+ entrants the
printed numbers restart in each grouping of 8, so the board carried two identical "match 10" boxes
and nothing said which bracket a player was in. `BracketGenerationService.ApaPodCount`/`ApaPodIndex`
resolve a node's grouping without touching the schema - each pod's nodes are offset by that pod's
share of the round, so the grouping is the node's position divided by its round's lanes per pod -
`MatchRowViewModel.ApaMatchLabel` prefixes the badge ("B2·10") and `BuildLoserToLabel` prefixes the
drop line ("Loser to B2·10"). A single grouping keeps the bare number, as before. Tests:
`ApaPodIndex_SplitsAMultiGroupingBoardByItsGrouping` (8 entrants all answer pod 1; 16 entrants give
two complete 13-node groupings, round 1's first four lanes in B1 and the next four in B2, one bracket
final each) and `MultiGroupingBoard_PutsTheGroupingOnEveryLabel` (badges B1·1..B2·4, loser lines
"Loser to B1·5".."Loser to B2·6", and both "Loser to B1·10" and "Loser to B2·10" present) - 339
total (189 Core, 14 Data, 136 App), build clean with 0 warnings. Verified in the running app against a
throwaway database: an 8-entrant pod's Display window shows the APA match numbers and "Loser to
5/6/10" under the boxes with no clipping, and the 16-entrant board shows B1/B2 badges and drop lines
on both the operator canvas and the Display window. Docs: FUNCTIONS.md, README and the in-app Formats
help describe the grouping prefix.

v0.51.3 complete: **the "Loser to ..." line is Modified Single Elimination only.** It went in
across the board (v0.51.1 on the operator's boxes, v0.51.2 on the Display window), but double
elimination isn't scored off the APA's printed board and doesn't need the line:
`TournamentStateService.BuildLoserToLabel` now answers null unless the bracket kind is Modified
Single Elimination, and both canvases only take the taller box (126px operator, 84px display) for
that format, so every other bracket keeps its original compact card. `DoubleElimination_NamesTheLosersRoundTheDropLandsIn`
became `DoubleElimination_HasNoLoserLineAnywhere`, asserting no line anywhere in that bracket. 337
tests pass (188 Core, 14 Data, 135 App), build clean with 0 warnings. Verified in the running app: the
double-elimination bracket shows no helper line and its cards are back to their old height, while
`ModifiedPod_NamesTheApaNumberTheLoserDropsInto` still pins "Loser to 5/5/6/6" and "Loser to 10/9"
for the modified pod. Docs: the double-elimination sentences added in v0.51.1-v0.51.2 are removed
from FUNCTIONS.md, README and the in-app help, and the Display window help now says the numbers and
the line are for Modified Single Elimination.

v0.51.2 complete: **the Display window's bracket cards show the "Loser to ..." line too.** v0.51.1
put the line on the operator's boxes only, so the projector showed a bare bracket while the
director's screen explained the drop. The read-only `MatchCardTemplate` now prints the same line, and
`DisplayWindowViewModel` builds its layout with a 232x84 box instead of the layout builder's
two-line 232x64 default, so the third line has room and can't clip. The change is template and
layout constants only - 337 tests still pass (188 Core, 14 Data, 135 App), build clean with 0
warnings, including the existing layout and zoom suites. Verified in the running app: the Display
window on a double-elimination event shows "Loser to LB Round 1" under both WB Round 1 cards and
"Loser to LB Final" under the WB Final card, with nothing on the losers-bracket boxes. Docs:
FUNCTIONS.md's Display window section and the in-app help now say the projector shows the same match
numbers and loser lines as the Tournament tab.

v0.51.1 complete: **each bracket box whose loser plays on now says where that loser goes.**
The bracket showed its shape but not the drop: match 7's loser quietly reappeared in box 10, and a
double-elimination director had to know the wiring to read a box. `TournamentStateService.BuildLoserToLabel`
follows the node's `FeedsIntoLoserNodeId` and names the destination the way that bracket is talked
about - the printed APA match number in a modified pod ("Loser to 10"; the crossing means box 7 names
10 and box 8 names 9) and the destination round's own title in double elimination ("Loser to LB Round
1") - and returns null when losing that box eliminates the entrant, so the line collapses on the
boxes that end a run and single elimination carries none at all. It sits under the action row in
secondary 10pt text, and the operator card grew from 108px to 126px to hold it. Tests:
`ModifiedPod_NamesTheApaNumberTheLoserDropsInto` (round 1 → 5/5/6/6, round 2 → 10/9, nothing on the
consolation, semifinal or bracket-final boxes), `DoubleElimination_NamesTheLosersRoundTheDropLandsIn`
and `SingleElimination_HasNoLoserLineAnywhere` - 337 total (188 Core, 14 Data, 135 App), build clean
with 0 warnings. Verified in the running app against a throwaway database: an 8-entrant pod shows
"Loser to 5"/"Loser to 6" under its four round-1 boxes and "Loser to 10"/"Loser to 9" under the
crossed round-2 boxes, with nothing on the elimination boxes and no clipping. Docs: FUNCTIONS.md
(both formats), README and the in-app Formats help. The Display window's read-only cards keep their
compact two-line height and don't show the line.

v0.51 complete: **every Modified Single Elimination box now carries the APA's printed
match number.** v0.50 made the app *play* the printed board; a director scoring off the APA sheet
still had to work out which of the thirteen boxes was "match 9". `BracketGenerationService.ApaMatchNumber`
derives the number from the node's own place in the bracket (Winners R1 → 1-4, Losers R1 → 5-6,
Winners R2 → 7-8, Losers R2 → 9-10, Final R1 → 11-12, Final R2 → 13), returns null for every other
format and restarts at 1 in each grouping of 8; `TournamentStateService` copies it onto each
`MatchRowViewModel` when it rebuilds the rounds, so the Tournament tab and the Display window label
their boxes from the same place. The badge is a small secondary-colour number in the card's top-left
corner and collapses to zero width for the other formats. Tests:
`ApaMatchNumbers_FollowThePrintedThirteenMatchBoard` (each printed number used exactly once in a
grouping of 8) and `ApaMatchNumbers_RestartInEachGroupingAndAreNullForOtherFormats` (a 16-entrant
field numbers its second bracket 1-13 again; single elimination and a missing bracket answer null) -
334 total (188 Core, 14 Data, 132 App), build clean with 0 warnings. Verified in the running app
against a throwaway database: an 8-entrant pod with round 1, both losers rounds and both winners
rounds played shows badges 1-10 in their printed slots, and the second-round losers land in the
*opposite* half's consolation boxes (match 7's loser in match 10, match 8's loser in match 9), which
is the crossing v0.50 fixed. Docs: FUNCTIONS.md's format section and the in-app Formats help now
name the numbering.

v0.50 complete: **Modified Single Elimination now drops its second-round losers the way the APA's board
prints it.** Checked against the APA's own "Modified Single Elimination Format" sheet (the 13-match
8-player board): matches 1-4 are round 1, 5-6 are the round-1 losers playing each other, 7-8 are the
round-1 winners playing each other, 9-10 pair the consolation winners with the **opposite** half's
second-round losers (match 9 is "W of 5 v L of 8", match 10 is "W of 6 v L of 7"), 11-12 are the
semifinals ("W of 7 v W of 9", "W of 8 v W of 10") and 13 is the final. The app already had the
right 13-match shape per pod - its playthrough test matched the count - but the receiving round was
wired lane-for-lane, so match 9 pitted W5 against L7 instead of L8 and a player who lost a first-round
match could be sent straight back into the same opponent. `BuildModifiedEliminationPod` now reverses
the Winners-Round-2 list before handing it to the shared `BuildLosersReceivingRound` (the
double-elimination helper itself is untouched and still pairs straight across, which is correct for
DE). The Final Four then lines up exactly with the printed board, because each undefeated winner
meets the crossed survivor from its own lane. Test: `CrossesTheSecondRoundDrops_LikeTheApaBoard`, a
theory over 8 entrants and 7-with-a-bye: it checks the wiring itself (each receiving match takes W of
its own half's consolation match and L of the other half's, never L of its own), then plays round 1,
Losers Round 1 and Winners Round 2 and asserts the two receiving matches hold {W5, L8} and {W6, L7} -
and specifically not {W5, L7}/{W6, L8} - and that the board still plays out to one champion when a bye
is in the field (totals read 327 at v0.50; the 7-entrant case took the suite to 328 - 182 Core,
14 Data, 132 App), build clean with 0 warnings. Docs: FUNCTIONS.md step 4 of the format now spells out the
crossing and the printed match numbers, and the in-app Formats help says the same.

v0.49 complete: **a ninth scheme, TAP League.** `ThemeMode.Tap` / `Palette.Tap.xaml` takes its
colours from the TAP Pool League's wordmark rather than from guesswork: the mark (tapleague.com's
logo file) is a crimson T, a navy P and the black outline between them, sampled as #D51633,
#003C79 and #000000. The mark is a red-and-blue mark on white, so the scheme is light - white
pages and cards on a pale blue-grey background, near-black-blue body text (#0A2038), the brand red
as the accent and the brand navy as the secondary accent. The red is used at its true value rather
than lightened: white caption text on #D51633 measures 5.26:1, so buttons and the selected tab
clear WCAG AA without moving off-brand, and the same red still stands 3.00:1 clear of the body
text. Measured: caption on the accent 5.26, body text on the page 15.04, secondary on a card
5.95, accent against body text 3.13. Because the pages are white it is one of the schemes that keeps
the system's light caption (`ResolveLightChrome`), with the HOME half of the wordmark pair left to
the USA Pool League's dark navy-and-red scheme, which is why TAP went light rather than a second
dark navy-and-red look. Tests: `ThemeServiceTests` now pins Tap's palette for both Windows
settings, and the palette suite (key parity, reachability, contrast, accent separation) picks the
new file up automatically - 326 total (180 Core, 14 Data, 132 App). Docs: README's scheme count,
FUNCTIONS.md's list and the in-app Appearance help.

v0.48 complete: **The Tournament tab's Round Robin list now has the same Zoom controls, wheel-zoom
and drag-to-pan as its bracket - and as the Display window.** The Display window has zoomed its
round-robin columns since v0.31 while the Tournament tab's list did not - which was the last place
the two windows diverged. `TournamentViewModel` gained the Display window's shape: `ShowZoomControls`
(`IsEliminationBracket || ShowFlatRounds`, so the toolbar cluster appears for either scaled view and
still hides for ring/chip) and `FitToViewport(contentWidth, contentHeight, ...)`, with
`FitBracketToViewport` now delegating to it. The list's `ScrollViewer` is wired to the same shared
`Services/BracketPanZoom` (wheel zooms about the pointer, left-drag on the gap between cards pans,
middle-drag anywhere pans, and a drag starting on a score box or table picker still belongs to that
control) and its `ItemsControl` carries the same `LayoutTransform` bound to `BracketZoom`, so the
three zoom entry points - buttons, wheel and Fit - all drive one scale. Fit needed one view-side
branch: the round columns have no precomputed layout size, so the button measures the rendered
`ItemsControl`'s `ActualWidth`/`ActualHeight` instead of `Bracket.Width`/`Height`, exactly as
`DisplayWindow` does. Tests: +9 App (`TournamentZoomTests`: `ShowZoomControls` true for Round Robin
and all three elimination formats and false for ring/chip, plus `FitToViewport` scaling to the
limiting dimension, clamping at both ends of the 15%-200% range, and ignoring a zero-size
viewport/collapsed ScrollViewer) for 324 total (180 Core, 14 Data, 130 App), build clean with 0
warnings. Docs: FUNCTIONS.md's zoom section now covers the round columns on both windows, and the
in-app help bullet says "bracket or Round Robin schedule". New capability, so 0.48.

v0.47.3 complete: **BCA Classic is no longer one flat black - its surfaces sit on a visible ladder.**
The scheme's darks were all crowded into the bottom of the range (`#121212` background, `#1A1A1A`
chrome/surface, `#222222` cards), so the window read as straight black with panels that barely
separated. The floor is lifted and the steps widened while staying strictly monochrome: background
`#262626`, window chrome and display surface `#333333`, control/input wells `#2E2E2E` (sitting under
the surfaces they sit in), cards `#3F3F3F`, rules `#565656` and selection `#5E5E5E`. Text moves with
it - `#C8C8C8` body and `#A6A6A6` secondary - which keeps exactly the contrast the v0.47.1 fix
established: 9.05:1 body on background, 4.33:1 secondary on cards, a near-black caption on the white
accent at 17.40:1, and the white accent still a clear step above body text at 1.67:1 (so winner names
and selected tabs keep reading as emphasis). Palette-only change, so the third number: 0.47.3.

v0.47.2 complete: **The Display window's bracket Zoom controls now look like the Tournament tab's.**
The two bracket views were already driven by the same view-model commands and the same shared
`BracketPanZoom` gestures, but the control row itself had drifted: the Display window's -/+ buttons
were 30px wide with an explicit 26px height, its readout 54px wide, and its gaps and Reset/Fit padding
8px, against 26px buttons, a 48px readout, 6px gaps and 6,2 padding on the Tournament tab. The
Display window now uses exactly the Tournament tab's metrics (only its explicit `Foreground`
references and its bracket/schedule tooltip stay, since those don't change the look), so the same
strip appears in both places. One deliberate difference remains and is now commented in the XAML: the
Display window shows the strip for a Round Robin schedule as well (it scales those columns), while
the Tournament tab's round-robin list has no zoom. Layout-only change, so the third number: 0.47.2.

v0.47.1 complete: **BCA Classic's white accent is now clearly brighter than its body text, and every
palette's contrast pairs are pinned by tests.** The bug: BCA used `#FFFFFF` as `AccentPrimaryBrush`
and `#F5F5F5` as `TextPrimaryBrush` - a measured 1.09:1, so a winning name (accent, bold) or a
selected tab hardly differed from ordinary text. The accent has to stay white for the scheme to read
as the BCA's black-and-white mark, so the fix is on the text side: `TextPrimaryBrush` is now
`#B4B4B4` (9.04:1 on the background, still comfortably readable) and `TextSecondaryBrush` `#8C8C8C`
(4.73:1 on cards), which puts the accent a clear two steps above the body text at 2.07:1.

Checked the other three new schemes' accent-on-accent caption pairs (the fill of the selected tab and
primary buttons, with `AccentPrimaryTextBrush` on it) and their body text, and added
`PaletteDictionaryTests` coverage so this class of bug can't come back quietly: the new
`EveryPalette_HasReadableTextAndCaptionPairs` computes real WCAG contrast from the palette XAML and
requires 4.5:1 for the accent caption, body text on the app and card backgrounds, and 3:1 for
secondary text on cards and surfaces; `EveryPalette_AccentStandsApartFromBodyText` requires the
accent to differ from body text by either 1.5:1 contrast or 0.30 saturation, so a white-on-white or
same-grey slip fails while the Nineball Tour's yellow-over-off-white passes on hue. Measured after
the fix (caption / body on background / secondary on card / accent vs text): BCA 18.88 / 9.04 / 4.73 /
2.07; APA 6.27 / 12.62 / 5.41 / 2.26; USA Pool League 7.28 / 15.02 / 7.32 / 2.18; Nineball Tour 13.09
/ 17.46 / 8.36 / 1.33 (hue-separated). The accent-vs-text check was verified by mutation: restoring
`#F5F5F5` fails it with "accent and body text are too alike: contrast 1.09:1 and saturation
difference 0.00". Tests: +2 App for 315 total (180 Core, 14 Data, 121 App), build clean with 0
warnings. Palette-only tweak plus tests, so the third number: version 0.47.1.

v0.47 complete: **Four league-inspired schemes join the appearance picker, and a test now makes it
impossible for a scheme to ship missing a brush.** The picker offers eight choices besides Match
Windows: Light, Dark, Slate and four new palettes named after the organisations whose colours they
borrow (the app is not affiliated with any of them, and the palette files say so):
`Palette.Apa.xaml` (the American Poolplayers Association's `#0063A8` Endeavour blue and `#003388`
Resolution blue on pale blue-white - a second light scheme), `Palette.UsaPoolLeague.xaml` (deep navy
surfaces with the USA Pool League's red as a lightened `#FF7A8A` accent so it stays legible as small
text), `Palette.Bca.xaml` (strictly monochrome after the Billiard Congress of America's black-and-
white mark - white as the accent, no hue at all) and `Palette.NineballTour.xaml` (near-black with
the 9-ball's `#FFD400` yellow, after the World Nineball Tour's broadcast graphics). Each carries the
same twelve brush keys; `ThemeMode`/`ThemeOption` grew the four members, `ResolvePaletteSource` maps
each to its file, and `ResolveLightChrome` now treats only Light and APA as light-chrome schemes, so
the navy, monochrome and black ones get the custom dark title-bar caption like Slate. The header
picker widened to 170px for the longer labels.

What makes this safe rather than just four more files is `PaletteDictionaryTests`, which reads the
palette XAML as XML (`XDocument`, no WPF `Application` needed) and pins three things: every
`Palette.*.xaml` declares exactly the same `x:Key` set as the Light palette (reporting the missing
and extra key names), every `ThemeMode` resolves - for both Windows settings - to a file that exists
and matches, and no palette file ships that no `ThemeMode` selects. That mattered because an
unresolvable `DynamicResource` fails *silently* in WPF: the property keeps its default, so a scheme
missing one brush would render black-on-transparent in one corner of one window rather than throw.
The test carries a guard against its own regression (it fails if the XAML scan parses fewer than ten
keys, or misses `AppBackgroundBrush`/`AccentPrimaryBrush`/`TextPrimaryBrush`), and it was verified by
mutation: deleting `CardBackgroundBrush` from `Palette.Bca.xaml` fails it with "Themes/Palette.Bca
.xaml is missing brush key(s) the Light palette defines: CardBackgroundBrush", and restoring the file
goes green again. The palettes are copied next to the test binaries by the test project's csproj
(rather than the test reaching up into the source tree), so it works wherever the build outputs go.
Tests: +4 App (`PaletteDictionaryTests`: the key-parity fact, both cases of the mode-resolution
theory, and the reachability fact) for 313 total (180 Core, 14 Data, 119 App), build clean with 0
warnings. Docs: FUNCTIONS.md section 9 lists the four schemes and their colours, README's feature
line now says eight schemes, and the in-app help's Appearance section covers them. New feature, so
0.47.

v0.46 complete: **The whole app can be themed Slate - or pinned to Light or Dark - from an
Appearance picker in the header, and the choice is remembered.** Until now the app had no colour
scheme of its own: `ThemeService` simply swapped `Palette.Light.xaml`/`Palette.Dark.xaml` to match
the Windows light/dark setting. There is now a third palette, `Themes/Palette.Slate.xaml` (cool
blue-grey: `#1E232B` background, `#2B323D` cards, `#7FB2E5` accent, contrast-checked text and accent
pairs), carrying exactly the same twelve brush keys as the other two - which is the whole trick, since
every themed brush in the app is a `DynamicResource` and the service swaps `MergedDictionaries[0]` as
a unit, so all four schemes repaint the main window, every modal dialog and the Display window
instantly with no restart. `Services/ThemeOption.cs` adds `ThemeMode` (`System`/`Light`/`Dark`/
`Slate`) plus the labelled `ThemeOption` rows the picker binds to ("Match Windows" reads better than
"System", and a fixed order is worth a tiny wrapper). `ThemeService` now exposes `SelectedOption`,
two-way bound to a new **Appearance** `ComboBox` in the app header next to **Backups**, and
`OnSelectedOptionChanged` applies the palette and persists the choice to
`%LOCALAPPDATA%\PoolTournamentManager\appearance.txt` beside the database; read and write failures
are swallowed (a jargon preference file must never block startup or a repaint), and nothing is
persisted before `Start()` so merely constructing the service (DI, or a test's view-model) can't
overwrite the operator's setting. `ResolvePaletteSource(mode, windowsIsLight)` is the one place the
mode-to-file mapping lives - `System` resolves through the OS registry value, the pinned schemes
ignore it - and `SystemEvents.UserPreferenceChanged` now bails out unless the mode is `System`, so
toggling Windows while a scheme is pinned no longer overwrites it. Native title bars needed a
separate fix: `ApplyTitleBar` used a bare `_isLight` flag, which would have given Slate the system's
*light* caption, so it is now `_lightChrome` resolved from the mode (Slate is dark, so it gets the
custom DWM caption painted from its own `WindowChromeBrush`/`TextPrimaryBrush`) and is reapplied to
every open window on each change. Tests: +11 App (`ThemeServiceTests` - an 8-case theory pinning
`ResolvePaletteSource` for all four modes against both Windows settings, the remembered-choice
round trip through a temp preferences file, an unrecognised saved value falling back to Match
Windows, and "selecting a scheme before Start writes nothing") for 309 total (180 Core, 14 Data, 115
App), build clean with 0 warnings. Docs: README's feature list, a rewritten FUNCTIONS.md section 9
(the four choices, where the picker lives, the settings file), and a new Appearance section in the
in-app help. New feature, so 0.46.

v0.45.1 complete: **The bracket can be grabbed and dragged, and the plain mouse wheel zooms it - on
the Tournament tab and in the Display window.** Both gestures live in one shared attached behaviour
(`Services/BracketPanZoom`: `IsEnabled`, `Zoom`, `ZoomInCommand`, `ZoomOutCommand`) wired onto the
bracket `ScrollViewer` in `MainWindow.xaml` and onto the bracket and round-robin `ScrollViewer`s in
`DisplayWindow.xaml`, replacing the Ctrl-gated code-behind wheel handlers both windows used before.
Zooming still goes through the view-models' existing `ZoomBracketIn`/`ZoomBracketOut` commands, so
the 15%-200% clamp and the 10%-per-notch step are unchanged and the +/- buttons, wheel and Fit all
agree; the behaviour reads the live scale through a two-way `Zoom` binding before and after the
command and, after forcing a layout pass (the `LayoutTransform` extent is only recomputed then),
re-scrolls by the ratio between the two so the point under the pointer stays under the pointer
rather than the view jumping towards the top-left corner. Panning is a left-drag on the bracket's
empty space or a middle-button drag anywhere: offsets are set from the drag's start point/offsets
(not accumulated per move, so clamped edges don't drift), the cursor becomes the four-way move
cursor while held, and capture is released on mouse-up or lost capture. A left-drag that starts on a
score box, table dropdown, Start/Finish button or scrollbar is left alone (the behaviour walks the
visual tree for `TextBoxBase`/`ButtonBase`/`ComboBox`/`Selector`/`ScrollBar`/`Slider`/`Thumb`), so
selecting text in a score box still works, and mouse-down is never marked handled, so clicking off a
half-typed score still commits it. Panning does nothing when the whole bracket already fits. The
Tournament tab's Round Robin list deliberately keeps ordinary wheel scrolling - only the scaled
bracket surfaces pan and zoom. Tests: +2 App
(`DisplayWindowZoomTests.ZoomCommands_StepTenPercentAtATime` and `_ClampAtBothEndsOfTheRange`, which
pin exactly what a wheel notch now runs) for 298 total (180 Core, 14 Data, 104 App), build clean with
0 warnings. Docs: FUNCTIONS.md gained a "Moving and zooming around the bracket" section and a
rewritten Display window zoom paragraph, and the in-app help's bracket bullet covers both gestures.
UI-only change, so the third number: version 0.45.1.

Post-v0.45 audit complete: **the Grand Final decider was the only result path that grew the
bracket's node graph, so no other path had the missing-`TrackNew` bug - and every remaining path is
now pinned by an App-level test through the real SQLite repository.** Walked every place that
creates a `BracketNode`, `Match`, `RingLedgerEntry` or `ChipGameEntry` while a result is being
recorded. `bracket.Nodes.Add` outside bracket generation happens only in
`CreateGrandFinalResetMatch` (fixed in v0.45). A Modified Single Elimination pod result, a
single-elimination bye cascade and a double-elimination losers drop all materialize their next
`Match` on nodes that already exist and are already tracked (`AdvanceInto`), and every one of them
is returned in `MatchRecordResult.NewMatches` for the caller's `TrackNew` loop. Ring money balls
and cash-outs append their ledger entry and go through `TrackNew`; a recorded chip game appends its
`ChipGameEntry` and does too. Resizing the field is the other creator: `RegenerateBracket` replaces
the bracket, its nodes and matches and tracks all three, `RegenerateRoundRobin` tracks its schedule,
and a ring-game late entrant gets a buy-in entry that is tracked. That found no production change to
make; what was missing was proof. Added 5 App tests (`ResultCreationTrackingTests`), each driving the
real `TournamentViewModel` against a temp SQLite file and then re-reading the tournament through a
fresh `DbContext` so a lost INSERT shows as a count that never reached the file: a whole MSE pod
played to its champion, an MSE field resized from 6 to 7 and then played out, ring payouts plus a
cash-out, a ring-game late entrant's buy-in, and a recorded chip game (the ring/chip paths were only
covered at the repository level before, never through the view-model). To make the MSE tests
honest they assert the persisted champion node is decided and the old node ids are gone after a
regenerate, not just that the in-memory collections look right. Tests: 296 total (180 Core, 14 Data,
102 App), build clean with 0 warnings. No behaviour change, so no FUNCTIONS.md or in-app help edit and
no version bump; still 0.45.

v0.45 complete: **The Double Elimination Grand Final's decider now saves, and the champion named is
whoever actually won the event.** Playing a Grand Final that the losers-side champion wins creates
the "Bracket Reset" decider as a brand-new `BracketNode` plus `Match`. The match was passed back
through `TrackNew`, but the node was not: left to change tracking's own discovery of a new entity in
an already-loaded `Bracket.Nodes` collection, EF Core marked it **Modified** rather than Added and
issued an UPDATE for a row that had never been inserted - SQLite reports "expected to affect 1 row(s),
but actually affected 0", so the save threw `DbUpdateConcurrencyException` and the decider was never
created. Nothing had exercised that path through the real repository before (the Core suite builds
brackets in memory); it surfaced while writing the Double Elimination click-through checklist.
`MatchRecordResult` now reports `NewNodes` alongside `NewMatches`, `CreateGrandFinalResetMatch`
returns the node it made, and `FinishMatchAsync` registers it with `TrackNew` so the INSERT happens.
Second, smaller fix in the same path: the "... wins the tournament!" status line named
`match.WinnerEntrantId` of whichever match was just finished, which for a corrected Grand Final that
keeps its already-played decider is the *runner-up* - it now reads
`PrizePayoutService.ComputeFinalResults` (the placement list Final Results shows, which for Double
Elimination takes the completed decider as the deciding match), falling back to the finished match's
winner only when a format has no placement list. Tests: +1 App
(`CorrectingTheGrandFinal_ThatKeepsItsPlayedDecider_KeepsItAndNamesItsWinner` plays a full
four-player Double Elimination event through the view-model and a real SQLite file - it fails on the
save without the node fix and on the champion name without the second one) for 291 total (180 Core,
14 Data, 97 App). Docs: FUNCTIONS.md and the in-app help already describe the decider and the
correction behaviour; it now actually persists and names the right player. Version synced to 0.45.

v0.44.1 complete: **A reopened match shows its recorded duration, not a clock that looks like it's
still running.** v0.44 made reopening non-destructive, which left the reopened match In Progress
with its original `StartedAtUtc` and `FinishedAtUtc`. That mattered on screen: the in-progress
grid's time line was a bare `ElapsedDisplay` ("04:12") whose value came from
`FinishedAtUtc ?? DateTime.UtcNow`, refreshed every second by the shared tick - frozen in fact,
because the finish time is kept, but reading exactly like a live timer that has been running since
the match first started, and with nothing saying it was history. `MatchRowViewModel` gained
`IsBeingCorrected` (In Progress **and** already carrying a `FinishedAtUtc` - no new persisted state)
and `ElapsedLabel`, which the in-progress grid now binds: a reopened match reads
"Recorded 04:12", a live one is unchanged, and `Tick()` skips a correcting row since there is
nothing to advance. The duration itself is untouched either way - `FinishedAtUtc ??=` already
keeps the original finish time, so a correction never adds table time. Tests: +2 App
(`ReopenedMatch_ShowsItsRecordedDuration_NotAClockRunningFromTheOldStart`,
`RunningMatch_ShowsALiveTimerWithNoRecordedPrefix`) and `ReopenSemifinal_Alone_KeepsThePlayedFinal`
now asserts the reopened box reads "Recorded <original duration>"; 290 total (180 Core, 14 Data, 96
App). FUNCTIONS.md and the in-app Tournament help say so. Version synced to 0.44.1.

v0.44 complete: **Correcting a score typo no longer throws away the matches already played.**
Reopening a finished match used to unwind the whole dependency graph immediately, so fixing a
typo in the losing score - the winner never changed - discarded the final and forced it to be
replayed. Unwinding is now deferred to the moment the corrected score is saved, and it only
happens when the winner actually changes: `ReopenMatch` just unlocks the match (InProgress, scores
and timestamps kept) and returns void; `BracketGenerationService.ApplyMatchResult` - the new body
of the old `RecordMatchResult`, which stays as a thin wrapper - decides first, via
`IsOutcomeUnchanged`, whether the downstream slots already hold the entrants the new result would
put there. Same winner and loser means yes: nothing is cleared, the played matches and their
results stand, and the tournament goes straight back to Completed. A changed winner takes the
same single `PlanReopen` traversal as before and discards the dependents. Because the decision is
read from the bracket's own propagated slots rather than a remembered old winner, it survives a
restart between reopening and finishing with nothing new persisted - and a Grand Final keeps its
decider (and that decider's result) when the losers-side champion's corrected score still wins it.
`MatchReopenResult` is replaced by `MatchRecordResult` (NewMatches/RemovedMatches/RemovedNodes/
InterruptedMatches) so the finish path can track both additions and deletions. The confirmation
is now "Correct a finished match?" and says only a changed winner costs the running match, since
nothing is stopped at reopen time - the stop happens when the changed score is saved, and the
status line then still names the stopped match by table and players. Tests: 288 total (180 Core,
14 Data, 94 App), including same-winner corrections that leave the final untouched across Single
Elimination, the Double Elimination losers bracket, the Grand Final decider and Round Robin
standings, plus the changed-winner discards those replaced and the drift test pinning
`DependentMatches` to what a changed result actually removes. Verified by the suites only; the
native message box was not clicked through, by the user's request. Version synced to 0.44.

v0.43 complete: **The reopen prompt and the reopen itself now share one traversal, and the prompt is
testable.** v0.42 computed the confirmation text with its own walk (`CollectDependents`) while
`ReopenMatch` unwound with another (`UnwindDownstream`/`UnwindFeed`), so the two could have drifted
apart - the prompt promising one thing while the reopen discarded another. Both now read a single
`ReopenPlan` built by one private `PlanReopen` traversal, which records the discarded matches (with
their nodes), the exact input slots to empty, and any Grand Final decider node; `DependentMatches`
returns the plan's matches and `ReopenMatch` executes it. The old two walkers are gone.

Confirmation testability: the yes/no question moved out of MainWindow's code-behind into a small
`IUserConfirmation` service (`Services/IUserConfirmation.cs` with a headless `AcceptingUserConfirmation`
default, and `Services/MessageBoxUserConfirmation.cs` answering "No" by default), injected into
`TournamentViewModel` and registered in DI. `ReopenMatchAsync` asks it before discarding anything, so
the whole decision is exercised headlessly - no synthetic input, no window. The Reopen button is a
plain command binding again. Tests: +1 Core (`DependentMatches_IsExactlyWhatReopenMatchDiscards` -
pins the prompt's list to the reopened result's removed list in both the losers-bracket and Grand
Final decider cases) and +3 App (`DecliningThePrompt_LeavesTheRunningMatchAlone` - prompt names Table
2, declining leaves the final running and the status line untouched; `AcceptingThePrompt_ReopensAnd
ReportsTheStop`; `ReopenWithoutAnInterruptedMatch_AsksNothing`). Verified by the suites only: the
native message box itself was not clicked through, by the user's request. Version synced to 0.43.

v0.42 complete: **Reopening a match asks before stopping a match that is being played.** v0.41
reported a stopped in-progress match afterwards; now the director decides up front. New read-only
`BracketGenerationService.DependentMatches` returns exactly what `ReopenMatch` would discard (the
transitive winner feeds, the losers-bracket drop, and a Grand Final decider) without touching
anything, and `TournamentViewModel.DescribeReopenInterruptions` filters it to matches currently
InProgress and words the warning with the match's table and players. `MainWindow`'s Reopen handler
(now a Click handler instead of a command binding, matching the Delete Tournament confirmation)
shows that warning in a Yes/No "Stop the match in progress?" box; **No** returns without changing
anything, **Yes** runs the same `ReopenMatchCommand`. The v0.41 status message is unchanged and
still reports the stop once the director goes ahead. Tests: +1 Core
(`DependentMatches_ListsWhatAReopenWouldDiscard_WithoutChangingAnything` - the in-progress final is
listed and nothing is mutated, a final feeds nothing, Round Robin has no bracket to unwind) and +1
App (`DescribeReopenInterruptions_NamesTheMatchInProgress_AndChangesNothing` - message names Table 2
and the seated player, the final keeps running after asking, and the warning clears once nothing
downstream is in progress). Version synced to 0.42; FUNCTIONS.md's "Correcting a finished match" and
the in-app Tournament help document the confirmation.

v0.41 complete: **Reopening a match now says when it stopped a match that was in progress.** The
v0.40 unwind discards every later match that depended on the result, which was correct but silent
about one case that matters: a dependent match could be mid-match on a table, so the director's
live match vanished with no explanation and an apparently free table. `MatchReopenResult` gained
`InterruptedMatches` - the subset of the discarded matches whose status was InProgress - and
`TournamentViewModel.DescribeReopen` reports it by table and players ("... - including the match in
progress (Table 2: Ann Lee vs Ben Baker), which has been stopped"), alongside the existing cleared
count. The behaviour itself is unchanged and deliberate (a match can't keep running on a result
that changed, and refusing the reopen instead would leave a director stuck with no way to unstart
it): the match is re-created Scheduled when the corrected result reaches it and must be started
again. Tests: +1 Core (`ReopenMatch_ThatFeedsAnInProgressMatch_ReportsItAsInterrupted` - the
in-progress final is reported, removed, and rebuilt as a fresh unstarted match) and +1 App
(`ReopenSemifinal_WhileTheFinalIsInProgress_StopsItAndSaysSo` - real view-model/SQLite: the final is
started on Table 2, the semifinal is reopened, and the status line names Table 2 and the stop while
nothing is left InProgress). Verified live in the app: started a final on Table 2, reopened its
semifinal from the bracket box, and read the stopped-match message and the reopened/rebuilt boxes
on screen. Version synced to 0.41; FUNCTIONS.md's "Correcting a finished match" and the in-app
Tournament help document the stopped-match behaviour.

v0.40 complete: **A tournament director can correct a finished match.** Every completed match
box on the Tournament tab now has a **Reopen** button (byes don't - they're generated from the
field size and have no score). `BracketGenerationService.ReopenMatch` puts the match back to
InProgress with its scores kept (the director changes the wrong number and clicks Finish, which
re-runs the normal `RecordMatchResult` path), sets the elapsed timer back to empty, and moves a
Completed tournament to InProgress so no champion is claimed in the meantime.

The hard part is everything downstream: a later match was played on the strength of a result that
just changed, so its entrants (and its own result) can no longer be trusted. `ReopenMatch` unwinds
that dependency graph transitively - winner feeds and, for Double Elimination, the losers-bracket
drop - clearing the specific slot each unwound node fed and discarding the dependent `Match` (via
the existing `ITournamentRepository.TrackRemoved`, which is why the `BracketNode.MatchId` Restrict
FK matters). The dependent node's other slot is left alone because that input came from a
different feeder whose result is still valid, so the node resolves again as the corrected result
re-propagates; the matches are re-created Scheduled with the corrected entrants. Reopening a
Double Elimination Grand Final also discards the decider node/match it had spawned, and reopening
the final re-opens the tournament. Round Robin needs no unwind (standings are computed from Match
rows on demand), so only the match and status change. Validation: only Completed, non-bye matches
can be reopened.

UI: `MatchRowViewModel.CanReopen` + a Reopen button beside the finished duration in the editable
match card, wired to a new `TournamentViewModel.ReopenMatchCommand` that tracks the removed
entities, saves, rebuilds rounds and reports how many dependent matches were cleared. Tests: 7
Core (`MatchReopenTests` - reopen keeps scores/status, a reopened semifinal discards the played
final and re-creates it with the corrected winner, byes and unfinished matches rejected, a
Double Elimination winners-bracket reopen clears the losers-bracket match it fed, a reopened
Grand Final discards its decider, Round Robin standings re-rank, and the corrected final moves
the prize to the new champion) and 3 App (`MatchReopenTests` - reopen-then-correct through the
real view-model and SQLite including the persisted delete of a played final, a reopened semifinal
leaving the final back at one known player plus TBD, and `CanReopen` for bye/in-progress cases).
Version synced to 0.40; FUNCTIONS.md gained "Correcting a finished match" (plus a Round Robin
note), and the README feature list and in-app Tournament help were updated.

v0.39 complete: **Automatic database backups with a one-click restore.** The app copies
`tournaments.db` into `%LOCALAPPDATA%\PoolTournamentManagerackups` before migrations run at
startup, keeps the five newest copies, and exposes the same service through a **Backups** button
in the app header. `DatabaseBackupService` uses SQLite's online backup API rather than `File.Copy`,
so copies include pages still sitting in the WAL file; `Restore` validates the chosen file
(`PRAGMA integrity_check` plus a `Tournaments` table check), takes a safety copy of the data it
replaces, clears pooled connections and deletes stale -wal/-shm sidecars before overwriting, and
the window then closes the app so the restored file is loaded fresh. A failed backup can never
block startup (it is logged and startup continues). Pruning covers the connection-pooling trap the
tests surfaced: the backup connections set `Pooling=false`, otherwise the new file stays locked
and `File.Delete` silently fails. Tests: 7 Data (`DatabaseBackupTests` - WAL content, pruning,
ordering, restore with safety copy, refusing foreign and garbage files) and 3 App
(`BackupsViewModelTests`). Also adds `.github/workflows/release.yml`: pushing a `v*` tag now
restores, tests, publishes the self-contained exe, verifies the `.iss` version matches the tag,
compiles the Inno Setup installer and attaches it to the GitHub Release. Version synced to 0.39;
FUNCTIONS.md gained Section 10 ("Your data, backups and restoring"), and the README feature list
and in-app Tournament help were updated.

v0.38 complete: four bug fixes, each with regression tests. **Add Entrant no longer
disappears when the only completed matches are first-round byes** - a bye is materialized as a
Completed match at generation time, so `ComputeCanAddEntrant`'s "has anything been played?" check now
ignores byes (`Status == Scheduled || IsBye`). Before that, adding an entrant was impossible for any
non-power-of-two Single Elimination field and for 6/7-entrant Modified Single Elimination pods. A new
`[Theory]` covers 3- and 5-entrant SE and 6-entrant MSE including the add round trip, and the Round
Robin completion check (safe because RR never materializes a bye) is documented as such. **The
tournament picker lists newest first** - `Tournament.CreatedAtUtc` replaces the random-GUID ordering
in `TournamentRepository.GetAllAsync` (the Id only breaks exact ties); migration
`20261126161522_AddTournamentCreatedAt` backfills existing rows from SQLite's rowid (insertion order,
one second apart), so old tournaments keep a sensible order and still sort below anything created
after the upgrade. Three Data tests pin newest-first ordering from out-of-order inserts, stable
tie-breaking, and the `UtcNow` default. **Prize payouts are paid in whole dollars** -
`PrizePayoutService.PrizePool` now returns the awardable whole-dollar amount (floored, never more than
was collected) and `ComputeRows` works in dollars: each placement group's share is floored to the
dollar and the dollars lost to rounding go to the highest places, so funded places add up to the pool
exactly (a $10 pool split 33.33/33.33/33.34 pays $4/$3/$3). Cents left after the host's cut stay with
the host, a deliberately partial structure (50%+30%) still pays only its configured share, and the
payout/pool readouts are whole-dollar formatted again. Two Core tests cover the reconciliation and the
never-overpay floor. **A ring-game payout can no longer overdraw the pot** - `RecordMoneyBall` caps
the 5-ball / 9-10-ball payout at what's left, the status line says the payout was capped, and the
emptied pot ends the session, so the ledger can never go negative. Two Core tests cover the capped and
the unchanged full-payout cases. FUNCTIONS.md and the in-app help were updated for the whole-dollar
prizes and the payout cap. The Tournament Settings form now offers **Seed by rating** only for Single, Double
and Round Robin (it appeared for Ring Game and Chip Tournament, where it did nothing) and hides the
entry-fee/prize section for **Modified Single Elimination** (a no-prize qualifier) as well as Ring
Game; 14 new App tests pin both predicates for all six formats, the Use Teams case and the change
notifications. Version synced to 0.38 (App `.csproj` + installer `.iss`); 255 tests green (81 App,
167 Core, 7 Data).

v0.37 complete: **Ring games now end on their own once the prize pool is fully paid out.** A ring
game could previously only finish by cashing players out until one remained, so a session whose
buy-in money had all been won just sat at a $0 pot. `RingGameService.RecordMoneyBall` now checks
`PotRemaining(tournament) <= 0` after applying a money-ball payout and, when the pot is empty, sets
`Tournament.Status = Completed` and clears `CurrentShooterEntrantId` - the same terminal state a
cash-out end produces, so the Tournament tab, Display window and ledger all finish consistently.
+1 Core test (`RecordMoneyBall_WhenPotDepletedToZero_CompletesTournament`: two $20 buy-ins with $20
payouts, 40 -> 20 -> 0, asserting the tournament is still InProgress after the first payout and
Completed with no current shooter after the second). Version synced to 0.37 (App `.csproj` +
installer `.iss`).

v0.36 complete: **Ring Game setup now asks whether the session is 9-ball or 10-ball, and the
rack-ending ball follows that choice.** New `RingGameType` enum (`NineBall`, `TenBall`) and a
`RingGameDetail.GameType` column (migration `20260711172716_AddRingGameType`: an additive INTEGER
defaulting to 0 = 9-ball, so sessions created earlier keep their behavior). The Tournament Settings
form gained a game-type picker ahead of the buy-in/payout fields; the "Made the 9 (rack over)"
button became **Made the 9/10 (rack over)** and the payout field is labelled 9/10-ball, because
payouts and the rotation are otherwise identical between the two games - only which ball ends the
rack changes. Other game types remain unsupported. `StartRingGame` takes the new type, so every
call site and test was updated, and FUNCTIONS.md plus the in-app ring-game help text were updated
with the picker, the button names, and the game description. 229 tests green.

v0.35 complete (Major): **Double Elimination now accepts any entrant count ≥2 and automatically
waitlists the overflow — any entrants beyond the largest power of two that fits sit on the waitlist
until the field grows to the next power of two, at which point the whole bracket (active + waitlist)
is regenerated at the new size.** Previously Double Elimination blocked non-power-of-two counts
entirely. The implementation adds `IsWaitlisted` boolean to `TournamentEntrant` (EF migration added);
rewrites `GenerateDoubleElimination` to compute `bracketSize = DoubleEliminationBracketSize(count)`,
mark entrants with `seed > bracketSize` as waitlisted, and feed only non-waitlisted seeds into the
bracket graph (so the bracket is always a perfect power of two — never padded with byes). The
`TournamentViewModel.AddEntrant` path removes the power-of-two guard and now reports waitlist status:
"Added [name]. X playing, Y waitlisted — add Z more to fill a [next-power-of-two]-player bracket."
`TournamentStateService` surfaces the waitlist as a new observable `Waitlist` collection (entrant
display names, sorted by seed), and `MainWindow.xaml` renders a collapsible "Waitlist" panel (only
shows when non-empty) with help text on the Tournament tab. `PrizePayoutService` excludes waitlisted
entrants from entry-fee counts and finishing placements (they didn't compete). Tests: new helpers
`DoubleEliminationBracketSize()` and `DoubleEliminationWaitlistCount()`; rewritten
`DoubleEliminationBracketTests` with 3 tests covering waitlist membership (lowest seeds), bracket
composition (power of two, no byes), and the "exactly 2 losses" property; new `PrizePayoutServiceTests`
case verifying waitlisted entrants are uncharged and unplaced; new `TournamentEntrantAdditionTests`
verifying end-to-end state wiring. 229 tests green (was 216; net +13 — the old non-power-of-two
tests replaced with new waitlist tests). Verified end-to-end in the rebuilt app on a 5-entrant
tournament (bracket of 4, 1 waitlisted). Version bumped to 0.35; EF migration
`20260711134213_AddEntrantWaitlist` added; app and installer versions updated.

v0.34.1 complete (UI-only): **Double Elimination and Modified Single Elimination brackets now use a
centre-out "bowtie" layout — the first round is generated in the middle column, the Winners side
progresses rightward to the final match, and the Losers side progresses leftward.** Previously the
winners and losers halves were stacked as two separate horizontal bands (winners on top, losers
below), both marching left-to-right, with the grand final trailing on the right. The rewrite of
`BracketLayoutBuilder` places the losers bracket in the columns to the *left* of the central first
round (one column per losers round, so the centre column index = losers-round count) and lays them
out leftward with mirrored connector elbows; the winners bracket (plus the MSE Final Four → Bracket
Final continuation) fans rightward as before. The losers champion is "added back to the winners
side" via a feedback lane routed *under* the whole bracket up into the Grand Final, so that long
hand-off reads clearly without crossing any match boxes (new `AddFeedbackLane`; `PositionedMatchViewModel`
gained `CenterX`/`Bottom`). Single Elimination is unchanged (no losers side → centre column is
column 0 → runs left-to-right exactly as before). `LayoutSide` gained `columnStep`/`leftward`/
`firstColumnCenterY` params to serve both directions from one algorithm; the losers side is centred
vertically on the (tallest) first-round column. `BracketLayoutBuilderTests` rewritten: the old
"losers band sits below winners" assertions are replaced by centre-out geometry checks (losers left
of the central first round, winners/final trailing right, grand final rightmost, feedback-lane
segment below every box); 216 tests green (was 215; net +1 App test). Verified end-to-end in the
app: opened the existing "9 Ball de" Double Elimination and, at Fit zoom, confirmed WB Round 1 as
the tall central column, WB rounds → WB Final → Grand Final fanning right, LB Round 1 → … → LB Final
fanning left, and the losers-champion lane spanning under the bracket into the Grand Final. Version
bumped to 0.34.1 (App `.csproj` + installer `.iss`); FUNCTIONS.md bracket-view section updated.

v0.34 complete: **Modified Single Elimination is now a true qualifier format — every group of 8 is
its own independent bracket that crowns its own winner, so a field of 24 finishes with three
winners (one per bracket), not one overall champion.** This replaces the old behavior, where every
pod produced 2 "reps" that fed a single cross-pod single-elimination stage down to one champion.
Now each pod runs its full ladder (Round 1 → Losers/Winners rounds → Final Four) and then a new
**Bracket Final** between its two Final-Four winners; there is no cross-pod stage at all —
`GenerateModifiedSingleElimination` lost the interleave/`BuildRepsStage`/`WireRepIntoSlot` code, and
`BuildModifiedEliminationPod` now wires its Final Four into a terminal `Final` round-2 node
(`PositionInRound = podIndex`). Completion is multi-terminal: `PropagateWinner` no longer marks the
tournament Completed the instant one champion node finishes; a new `AllChampionNodesComplete` gates
completion on *every* no-onward-feed node (one per pod for MSE, exactly one for Single Elimination,
never reached for Double Elimination's Grand-Final path) having a completed match. Valid entrant
counts changed from "≥8" to "splits into brackets of 6-8": `IsValidModifiedSingleEliminationCount`
now requires `count ≥ 6 && 6·ceil(count/8) ≤ count`, so 6/7 (single bracket) are allowed and
9/10/11/17 are rejected (a bracket would fall under 6). Per the user's choice this is a
**qualifier format with no prize pool**: `PrizePayoutService.ComputePayouts` returns empty for MSE,
a new `ComputeQualifiers` returns each pod's winning entrant, and `ComputeFinalResults` returns
those winners as zero-prize 1st-place rows. The UI lists each bracket winner as **"Qualified"**
(new `FinalResultRowViewModel.Qualifier`), hides the Prize Payouts panel for MSE, and titles the
Final-side rounds "Final Four" / "Bracket Final". Byes are unchanged (random draw already places
them on random entrants and reshuffles them with the field). Tests: `ModifiedSingleEliminationBracketTests`
and the MSE case in `PrizePayoutServiceTests` were rewritten for independent brackets/qualifiers
(valid/invalid count coverage, one-winner-per-bracket play-to-completion, a 16-entrant playthrough
proving a bracket finishing early does NOT end the tournament and that two co-equal winners result);
215 tests green. Verified end-to-end in the app: created a 16-entrant MSE, and the bracket rendered
as two independent mini-brackets — a "Final Four" column of 4 boxes feeding a "Bracket Final" column
of exactly 2 boxes (one winner per bracket) with no column beyond it. Version synced to 0.34 (App
`.csproj` + installer `.iss`); README/FUNCTIONS updated.

v0.33.1 complete: **The Display window no longer leaves stale tournament chrome on screen when no
tournament is selected or the one it was showing is deleted.** Investigation (driving the running
app, capturing the Display window via `PrintWindow` so an occluded window still renders) confirmed
the bracket itself already cleared on both the Tournament screen and the Display window in every
case — the only leftover was the Display window's always-visible **"Now Playing"** section, which
lingered over an empty body. Gated that section on a new `DisplayWindowViewModel.HasActiveTournament`
flag (set in `RebuildBracket`, notified alongside the other bracket flags), so the whole section
disappears when `State.ActiveTournament` is null. Also added `FallbackValue='No tournament selected'`
to the header title binding (its existing `TargetNullValue` never fired: with no tournament the whole
`ActiveTournament` source is null, a broken binding path, which resolves via `FallbackValue` not
`TargetNullValue`). Net effect: with nothing selected the Display window shows a clean "No tournament
selected" header and nothing else. Regression guard: `BracketAutoClearTests` (2 tests) asserts
`IsEliminationBracket`/`Bracket.Boxes`/`HasActiveTournament` all clear on both view models after both
delete and deselect. Verified end-to-end live via `PrintWindow` before/after: 9-Ball bracket showing →
delete → clean "No tournament selected" empty state, and opening the Display window with nothing
selected shows the same clean state. Version synced to 0.33.1 (App `.csproj` + installer `.iss`);
FUNCTIONS.md Display-window section documents the auto-clear behavior.

v0.33 complete: **When a tournament completes, a "Final Results" column shows every entrant's
finishing placement plus any prize their place earned — on both the Tournament tab and the Display
window — and the Display window can now go full screen.** The existing `PrizePayoutService` was
refactored: its placement→payout body was extracted into a private `ComputeRows`, and a new public
`ComputeFinalResults(tournament)` returns a row for **every** placed entrant (prize `0` when no prize
places are configured or the place isn't funded) — unlike `ComputePayouts`, which still returns empty
with no prize places. Both return empty for Ring Game and for elimination brackets that haven't
completed. `TournamentStateService` gained `ShowFinalResults` + a `FinalResults`
(`FinalResultRowViewModel`) collection, rebuilt from `ComputeFinalResults` only once `Status ==
Completed` (wired through the existing `RebuildPrizePayouts`/`ClearPrizePayouts`, so all three
placement formats are covered), plus a derived `ShowPrizePayoutsPanel = ShowPrizePayouts &&
!ShowFinalResults` so the standalone Prize Payouts panel yields to the fuller Final Results column at
completion (no double-listing). `FinalResultRowViewModel` formats the place ("1st", tied "3rd-4th"),
name, prize (blank when zero), and an `IsChampion` flag (1st row bold).

UI: a right-hand Auto-width column added to the Tournament tab (`TournamentRoot` grid) and the
Display window (outer grid), collapsed to zero width until `ShowFinalResults`. The Display window
also got a **Full Screen (F11)** button (header) and `KeyDown` handling — F11 toggles borderless
maximized true full screen (Normal→Maximized bounce so an already-maximized window still covers the
taskbar), Esc exits; prior chrome/state is saved and restored. Contextual help (Tournament tab) gained
a "How Round Robin standings are decided" section (wins → head-to-head → point differential/"Diff" →
games-won %, applied strictly in order) and Final Results + full-screen notes; README/FUNCTIONS
updated to match.

+3 Core tests (`PrizePayoutServiceTests`: `ComputeFinalResults` lists every entrant with zero payout
when no prize places exist; includes unfunded places alongside funded ones; empty for Ring Game) —
200 tests total. Version synced to 0.33.0 (App `.csproj` + installer `.iss`). Verified end-to-end:
selected the completed Round Robin "test 3" and the Final Results column showed 1st–7th in standings
order (champion bold); opened the Display window and confirmed the same column plus a working Full
Screen toggle (borderless full-monitor, button flips to "Exit Full Screen"); and opened the Tournament
help modal and confirmed the new Round Robin standings section renders. Fixed one real bug found in
testing: the Tournament-tab Final Results name column had an explicit `<TextBlock.Style>` (for the
champion-bold trigger) but no local `Foreground`, so it lost the implicit TextBlock style's foreground
and rendered near-white on the light card — added an explicit `Foreground` (see NOTES.md).

v0.32 complete: **Chip Tournaments can assign starting chips by skill range, and the tournament
director can add/remove a player's chips mid-event.** Starting chips are no longer one flat number
for everyone: on the Tournament Settings tab, ticking **Assign starting chips by skill rating**
reveals a rating picker (Fargo/TAP/APA 8-Ball/APA 9-Ball) and an editable list of **chip ranges**
(Min/Max/Chips; a blank bound = open-ended). Ranges evaluate first-match-wins in order; a player
with no rating in that system, or who fits no range, falls back to the plain "Starting chips per
player" value. The example from the request (650+→3, 550-649→4, 450-549→5, under 450→6) is
pre-seeded the first time the box is ticked. Each entrant's chips are **snapshotted** at create/edit
time onto `TournamentEntrant.StartingChips`, so later edits to a player's rating never change an
already-running event.

Data model: new `ChipStartingRule` child entity (Min/Max/Chips/Sequence, cascade FK to
`ChipGameDetail`), `ChipGameDetail.ChipRatingSystem` (nullable), and two new `TournamentEntrant`
columns - `StartingChips` (int?, the per-player snapshot) and `ChipAdjustment` (int, the director's
running +/- delta). Migration `AddChipSkillRangesAndAdjustments` (additive: two columns on
TournamentEntrants, one on ChipGameDetails, the new ChipStartingRules table). `ChipGameService` now
computes each entrant's chips as `BaseChips = (snapshot ?? flat default) + ChipAdjustment - losses`
in all three replay sites (table board, standings, chip-count check); `StartChipTournament` takes an
optional rating system + rules and snapshots per-entrant chips; `ResolveStartingChips`/`RatingValue`
map a player's rating (TAP parsed from its string) to a range; and the eliminated-order rank is now
built from every zero-chip entrant (not just game-eliminated ones) so a penalty-to-zero can't throw.

Director control: a new `AdjustChips(tournament, entrantId, delta)` service method (rejects going
below zero; a +delta can revive a just-eliminated player and reopen an InProgress event, recomputing
eliminations/completion), surfaced as an **Adjust** column of −/+ buttons on each standings row
(gated by `State.ChipCanAdjust`, hidden once complete; "−" disabled at zero chips) wired to a new
`AdjustChipsCommand`. The chip status line reads "chips by {rating} rating" instead of "N chips each"
when skill-based.

+9 Core tests (`ChipSkillChipsAndAdjustmentsTests`: per-player chips by Fargo with unrated/out-of-range
fallback; TAP parsed from string; rejects empty/zero-chip rule sets; add/remove adjust; can't go below
zero; penalty-to-zero eliminates but keeps a place while others remain; +chip revives an eliminated
player in progress; taking the second-to-last player to zero completes and then rejects further
adjustment) - 197 tests total. Version synced to 0.32.0 (App `.csproj` + installer `.iss`). Verified
end-to-end: the existing "test chip" tournament still loaded after the migration ("3 chips each",
backward-compatible); clicked **+** in its standings and a player went 3→5 with an "Added 1 chip"
status; and on the Settings tab, selecting Chip Tournament + ticking skill chips showed the Fargo
rating picker and the four pre-seeded example ranges with Add/remove controls.

v0.31.1 complete (UI): **Round and section labels now sit on an opaque chip instead of relying on
a text stroke, so they stay readable over any background.** The v0.31 `OutlinedTextBlock` stroke
didn't give enough contrast where a label crossed the watermark's solid-white disc, so it's been
removed (control deleted) in favor of putting each label on a small rounded `Border` filled with
`CardBackgroundBrush` (an opaque theme surface, 1px `AppBorderBrush` outline) - the chip blocks the
watermark behind the text and guarantees the palette's text-on-surface contrast in both themes.
Applied to all three label kinds: the round-robin round titles (DisplayWindow.xaml) and, in the
shared Themes/BracketTemplates.xaml, the bracket round headers (`BracketHeaderTemplate`, chip centred
in its column) and section labels (`BracketSectionLabelTemplate`, "Winners/Losers Bracket") - so the
operator Tournament tab gets the same chips, not just the Display window. Version synced to 0.31.1
(App `.csproj` + installer `.iss`). No test count change (pure XAML/presentation; the v0.31
`DisplayWindowZoomTests` still cover the zoom logic) - 188 tests total. Verified end-to-end on the
Display window: the Round Robin "test 3" round titles ("Round 2" over the white 9-ball disc) and the
"Test Double Elimination" bracket labels ("Winners Bracket", "WB Round 1", and "WB Final" sitting
right on the white 8-ball disc) all render on legible chips.

v0.31 complete: **The Display window's zoom now works for Round Robin (not just elimination
brackets), and the round-column titles get a stroke so they stay legible over the faded ball
watermark.** The zoom controls (−/+/Reset/Fit and Ctrl+mouse-wheel) previously only showed for the
elimination bracket; a new `DisplayWindowViewModel.ShowZoomControls` (`IsEliminationBracket ||
ShowFlatRounds`) shows them for Round Robin too, and the round-robin `ItemsControl` now scales via a
`LayoutTransform` bound to the same `BracketZoom`. `FitBracketToViewport` was generalized into a
shared `FitToViewport(contentW, contentH, viewportW, viewportH)` (still clamped to the 0.15–2.0
range); the round-robin "Fit" reads the content's unscaled extent off the rendered element
(`RoundRobinContent.ActualWidth/Height`, which a `LayoutTransform` leaves untransformed) since it has
no precomputed layout size like the bracket does. Ctrl+mouse-wheel zoom is wired to the round-robin
`ScrollViewer` too (shared `HandleZoomWheel` in code-behind).

The round-column title ("Round 1", …) sits directly over the full-window watermark with no card
behind it, so in dark mode its light text vanished against the watermark's solid-white disc. A new
`Controls/OutlinedTextBlock` (a `FrameworkElement` that draws the glyph geometry with both a fill
`Brush` and a stroke `Pen`, since WPF's `TextBlock` has no text outline) renders the titles with a
`Stroke` of `AppBackgroundBrush` (the theme's own background, so the outline contrasts the fill in
both light and dark themes) — legible over the white disc, the colored stripe, and the dark
surround alike. Font properties reuse the inherited `TextElement` attached properties so it reads
like a normal `TextBlock` in XAML.

Version synced to 0.31.0 across the App `.csproj` and the installer `.iss` (continuing the v0.30
practice of keeping them in step with the release).

+9 App tests (`DisplayWindowZoomTests`: `ShowZoomControls` true for bracket/round-robin and false for
ring/chip across a `[Theory]`; round robin shows flat rounds; `FitToViewport` scales to the limiting
dimension, clamps to the 0.15 floor, and ignores non-positive inputs); 188 tests total. Verified
end-to-end: opened the Display window for the live Round Robin "test 3", confirmed the Zoom controls
now appear and the round titles ("Round 2"/"Round 3") render with a clear dark outline right where
they cross the white ball disc; clicked **Fit** and watched the whole six-round schedule scale down
to 41% to fit the window.

v0.30 complete: **The app now has an About box, opened by an "About" button in the header that's
visible on every tab.** A new `About/AboutInfo.cs` exposes the product metadata - app name, a short
description, copyright, the GPL-3.0-or-later license line, the
repository URL, and the runtime - with the **version read from the running assembly**
(`Assembly.GetExecutingAssembly().GetName().Version`, formatted to the app's `0.<major>[.<ui>]`
scheme) so it can never drift from the build. `AboutWindow` (a themed modal in the same pattern as
the help/editor dialogs) shows the logo, name/version, description, copyright/license, a clickable
repository `Hyperlink` (opens in the default browser via `Process.Start`/`UseShellExecute`), and the
runtime, with a Close button. The launcher is a new keyed `SubtleButtonStyle` (quiet accent-outlined
button, fills on hover) added to the header `DockPanel` next to the logo/title - the header sits in
the window's Row 0 above the `TabControl`, so it's reachable from every tab, not per-tab like the
"?" help buttons.

As part of this the stale version numbers were synced to the real release: the App `.csproj`
`<Version>`/`AssemblyVersion`/`FileVersion` and the installer's `PoolTournamentManager.iss`
`MyAppVersion` were all `0.24.0` while the git tags had moved on to v0.29; all are now `0.30.0` so
the About box, assembly metadata, and installer filename agree.

Fixed one bug found during end-to-end verification: the repository `Hyperlink`'s `NavigateUri`/
`Run.Text` bindings to the get-only `AboutInfo.RepositoryUrl` defaulted to a writable binding mode
and threw "a TwoWay or OneWayToSource binding cannot work on the read-only property" at runtime;
pinned both bindings to `Mode=OneWay`.

+2 App tests (`AboutInfoTests`: product metadata fields are populated and contain the expected
copyright/license/URL markers; `VersionDisplay` reflects the assembly version in the app's scheme
and is never the "unknown" fallback); 179 tests total. Verified end-to-end: launched the app,
clicked **About** in the header and confirmed the modal opened titled "About Pool Tournament
Manager" showing the logo, "Version 0.30" (read from the assembly), the description, copyright ©
2026 James Milne, the GPL-3.0-or-later license line, the clickable GitHub link,
and ".NET 8.0.28 · WPF", all dark-themed to match the app.

v0.29 complete: **Each tab now has a contextual in-app help guide, opened by a small round "?"
button in the tab's top-right corner.** The end-user manual (FUNCTIONS.md) is now surfaced inside
the app itself, per-tab. A new `Help/HelpContent.cs` defines a tiny content model
(`HelpTopic`/`HelpBlockKind`/`HelpBlock`/`HelpDocument`) and a static `HelpContentProvider.For(topic)`
that returns the guide for one tab as an ordered list of styled blocks (heading, subheading,
paragraph, bullet) - the content is authored in C# via a small fluent `Builder`, kept free of any
presentation markup and mirroring the matching FUNCTIONS.md sections. `HelpWindow` (a themed modal
in the same pattern as the Player/Team editors - `ThemeService.ApplyTitleBar` on `SourceInitialized`)
renders a `HelpDocument`: a title, a scrolling body whose blocks are styled purely by their
`HelpBlockKind` via `DataTrigger`s (accent subheadings, blue bullet glyphs), and a Close button, all
in `DynamicResource` brushes so it follows the live light/dark theme. A keyed `HelpButtonStyle` (in
Themes/Generic.xaml) draws the hollow accent-outlined "?" circle that fills on hover; one instance
sits on each of the four tabs (Players/Teams toolbars, the Tournament tab's "Tournaments" heading,
the Tournament Settings header), each carrying its `HelpTopic` in `Tag`. A single
`MainWindow.HelpButton_OnClick` reads that `Tag` and opens the modal for the right topic.
+5 App tests (`HelpContentProviderTests`: every tab returns a non-empty document that opens with a
heading and has no blank blocks; every defined `HelpTopic` is wired up, guarding against the empty
default); 177 tests total. Verified end-to-end: launched the app, clicked the Players tab's "?" and
confirmed the modal opened titled "Players Tab — Help" with a bold heading, accent-colored
subheadings ("Adding a player" etc.), blue bulleted steps, a scrollbar, and a dark-themed title bar
matching the app. The other three tabs' buttons use the identical handler and modal, differing only
in the content string the provider returns.

v0.28 complete: **Bracket/Round Robin tournaments now sit at a new NotStarted status until
their first match actually starts, which unlocks reshuffling the bracket and editing the
tournament's settings in place.** `TournamentStatus.Setup` (previously declared but never
actually reached - every generator set `InProgress` immediately) is renamed `NotStarted` and is
now the real status a fresh Single/Double/Modified Single Elimination or Round Robin tournament
sits at: `BracketGenerationService`'s three `Generate*` methods and
`RoundRobinSchedulingService.GenerateSchedule` now set `NotStarted` instead of `InProgress`, and
`TournamentViewModel.StartMatchAsync` flips it to `InProgress` the moment the tournament's first
match is actually started (Ring Game/Chip Tournament are unaffected - they still go straight to
`InProgress` on creation, since they have no bracket to review first). Three new capabilities
hang off this:
- **Reshuffle Bracket** (Tournament tab, next to Add Table) - regenerates the bracket/schedule
  from a 100% random shuffle of the same entrants, `SeedingService.RandomDraw` (refactored out
  of `BracketGenerationService`'s private Modified-Single-Elimination-only draw so it's reusable),
  ignoring the tournament's configured rating-seeding entirely. Only shows while NotStarted;
  disappears for good once a match starts.
- **Edit Tournament** (Tournament tab list, next to Delete Tournament) - only shows for a
  NotStarted tournament; reopens it on the Tournament Settings tab with every field pre-filled
  (`TournamentViewModel.BeginEditTournament`), swapping **Create Tournament** for **Save
  Settings**. Saving (`SaveTournamentSettingsAsync`) wipes the tournament's entrants/tables/
  bracket/schedule/prize places/ring-or-chip detail (`ClearTournamentContent` - dependents with a
  required FK to `TournamentEntrant`, like `Match`, must be cleared *before* `Entrants` itself, or
  EF Core throws a "relationship... severed" error) and rebuilds everything fresh from the form
  via a new shared `PopulateTournamentContent`/`ValidateTournamentForm` (extracted from
  `CreateTournamentAsync`, which now just calls the same two methods on a brand-new `Tournament`) -
  same tournament record/Id, no duplicate in the list.
- **Auto-switch to the Tournament tab** after every create or save - `TournamentViewModel` fires a
  `TournamentReady` event that `MainWindowViewModel` turns into `SelectedTabIndex = 2`, bound to
  the main `TabControl`'s `SelectedIndex`; the Edit button's click handler sets the same property
  directly (`= 3`) to jump to Tournament Settings.

The Tournament tab's status filter gained a **Not Started** option alongside All/In Progress/
Completed. +4 App tests (create leaves a bracket format NotStarted with Reshuffle/Edit available;
starting the first match flips it to InProgress and hides both; Reshuffle ignores rating-seeding
across repeated draws and is a no-op once a match started; edit-then-save rebuilds in place under
the same Id); 8 renamed/updated Core test assertions that previously expected immediate
`InProgress` after bracket/schedule generation now expect `NotStarted`; 172 tests total. Verified
end-to-end: created a live 4-entrant Single Elimination tournament (auto-landed on the Tournament
tab, NotStarted, Reshuffle Bracket and Edit Tournament both visible), reshuffled it and watched the
rating-sorted seeding scramble, edited it (changed table count 4->6, auto-returned to the
Tournament tab), started its first match and watched both buttons disappear and the sidebar status
flip live to InProgress with no manual refresh, then confirmed a Chip Tournament still goes
straight to InProgress with neither button ever appearing.

v0.27.3 complete (UI): **Fixed the Display window's ball watermark (v0.27.2) rendering its white
areas as see-through instead of solid white.** The watermark previously applied `Opacity="0.28"`
once on the whole `Viewbox`, which faded every shape - including the white ones - toward whatever
was behind them; since the window background is near-white, the white parts (the ball body on the
9/10-ball, the number-circle on all three) blended almost invisibly into it instead of reading as a
crisp white disc. Fixed by moving `Opacity="0.28"` onto each individual black/colored shape (the
8-ball's outer ring, the 9/10-ball's stripe `Rectangle` and ring `Ellipse`, and every ball's number
`TextBlock`) and leaving the white `Ellipse`s with no `Opacity` set (fully opaque). No test count
change (pure XAML tweak). Verified end-to-end: reopened the Display window for the live "Full
Bracket Verify SE8" (8-ball) tournament and confirmed the number-circle now renders as a solid
white disc with a clearly legible faded "8"; created and deleted a second "Nine Ball Watermark Test
2" tournament and confirmed its 9-ball watermark shows a solid white ball body with a faded yellow
stripe and faded ring/number, instead of the stripe and background bleeding through the white area.

v0.27.2 complete (UI): **The Display window now shows a large, faded ball graphic behind the
bracket, filling the whole window.** Which ball shows - 8, 9, or 10 - depends on the active
tournament's `GameType` (`DisplayWindowViewModel.IsEightBallGame`/`IsNineBallGame`/`IsTenBallGame`,
recomputed in `RebuildBracket()` alongside the existing bracket-shape flags). Each ball is drawn as
vector XAML (an `Ellipse` + a `Rectangle` stripe clipped to a circle via `Grid.Clip` for the 9/10
ball, plus a white number-circle and `TextBlock`) rather than a bitmap asset, so it stays crisp at
any window size; a `Viewbox` with `Stretch="Uniform"` scales it to fill the window without
distorting it into an oval. Sits as the first (bottommost) child of the window's root `Grid` with
`Grid.RowSpan="4"` and a `-20` margin to cancel the root `Grid`'s own margin, so it extends
edge-to-edge behind the header, "Now Playing" board, and bracket/rounds/standings content, all of
which render on top of it normally. Opacity is 0.28 (middle of the requested 25-30% range). No test
count change (pure XAML/view-state addition, nothing in Core/Data). Verified end-to-end: opened the
Display window for the live 8-ball "Full Bracket Verify SE8" tournament and confirmed the faded
8-ball (black ring, white number-circle, "8") rendered behind the bracket tree with the Final
round's match card correctly drawn on top of it; created a temporary "Nine Ball Watermark Test"
tournament (GameType = NineBall), confirmed its Display window showed the yellow-striped 9-ball
watermark instead, then deleted the test tournament.

v0.27.1 complete (UI): **The app icon and header logo changed to a new alligator-with-pool-balls
image** ("Alligator will pool balls in mouth (1).png" in `images/`, replacing the previous
cue-holding alligator sourced from "You Chalkin To Me.png"). `Assets/AppIcon.ico` (16/32/48/256,
PNG-compressed frames for crisp alpha transparency at every size) and `Assets/Logo.png` (1024px,
transparency-keyed) were regenerated from the new source image via a from-scratch square crop -
no code changes, since both files are referenced by the same paths already (`ApplicationIcon` in
the `.csproj`, and `Icon="Assets/Logo.png"` / the header `Image` in MainWindow/DisplayWindow/
PlayerEditorWindow/TeamEditorWindow XAML). No test count change (pure asset swap). Verified
end-to-end: built and ran the app, confirmed the new icon renders correctly in the title bar and
36x36 header image on the Players tab, and extracted the icon embedded in the built .exe
(`Icon.ExtractAssociatedIcon`) to confirm the taskbar/Explorer icon matches at 256x256 - also
spot-checked the 32x32 and 16x16 frames upscaled, confirming the eyes and the yellow/black/blue
pool balls stay legible even at the smallest title-bar size.

v0.27 complete: **The Tournament tab's table-assignment workflow is simpler and safer.** The
"Tables:" row now shows just a count (e.g. "Tables: 4") instead of a card per table - the
per-table cards weren't adding information beyond what the picker below already shows. The
**Save Table Assignments** button is gone: assigning a table to a match and clicking **Start**
already calls `SaveChangesAsync()` (to persist the match's new `InProgress` status), and that
same call persists the table assignment along with it, so the separate manual save step was
redundant. The match's table-picker `ComboBox` (`MatchRowViewModel.AvailableTables`, computed by
`TournamentStateService.ComputeAvailableTables`) now also excludes any table currently occupied
by another `InProgress` match - previously it listed every table regardless of use, relying on a
`StartMatchAsync` validation message to reject a double-booked table after the fact - and lists
the remaining tables in numerical order by parsing the digits out of each "Table N" label
(`Table 10` now sorts after `Table 9` instead of alphabetically between `Table 1` and `Table 2`),
since the underlying `tournament.Tables` collection order isn't guaranteed to match table numbers
once reloaded from the database. +1 App test (`TableAssignmentAvailabilityTests` - starts a match
on a table that's neither first nor last in table-number order, then asserts the other startable
match's `AvailableTables` excludes exactly that table and stays numerically sorted); 40 App tests
total, 168 overall. Verified end-to-end: on the live "Full Bracket Verify SE8" tournament (4
tables), assigned Table 2 to one Round 1 match and clicked Start - the "Tables:" count stayed
correct, no Save button was present, and the other Round 1 match's dropdown showed Table 1, Table
3, Table 4 in that order with Table 2 correctly missing.

v0.26 complete: **The elimination bracket can be zoomed in/out and fit-to-screen, in both the
Tournament tab and the Display window.** A "Zoom: - 100% + Reset Fit" toolbar appears next to "Open
Display Window" on the Tournament tab, and below "Now Playing" on the Display window, whenever an
elimination bracket (Single/Double/Modified Single Elimination) is showing. `BracketZoom` (a
clamped 0.15-2.0 double, default 1.0) lives independently on `TournamentViewModel` and
`DisplayWindowViewModel`, and is applied via a `ScaleTransform` on the bracket `Grid`'s
`LayoutTransform` - `LayoutTransform` rather than `RenderTransform` so the surrounding
`ScrollViewer` re-measures at the scaled size and its scrollbars/extent stay correct at any zoom
level, instead of the scaled content clipping or the scrollbar range staying stuck at the unscaled
size (see NOTES.md). Ctrl+MouseWheel over the bracket zooms it too (mirrors the +/- buttons), while
a plain wheel scroll still pans the `ScrollViewer` as before. The new **Fit** button (a code-behind
click handler, since it needs the `ScrollViewer`'s measured viewport size, which the ViewModel has
no way to know) computes `min(viewportWidth/Bracket.Width, viewportHeight/Bracket.Height)` and sets
that as the zoom, so a bracket of any size - even one much larger than 100% would show on screen -
scales down to fit entirely in the visible area with no scrolling. No test count change (pure
UI/view-state addition, nothing in Core/Data). Verified end-to-end: zoomed the Tournament tab's
live "Full Bracket Verify SE8" bracket to 150% (boxes/text scaled up cleanly, scrollbars appeared
correctly), Reset back to 100%, then shrank the window so the 3-round bracket no longer fit and
clicked **Fit** - it zoomed to 44% and the whole Round 1 -> Semifinals -> Final tree became visible
with no scrollbars; separately opened the Display window and zoomed its own independent copy out to
60% via the +/- buttons (whole bracket shrank and stayed readable, no clipping or broken
connectors) - confirming the two windows' zoom levels are independent.

v0.25 complete: **Finishing a bracket match no longer freezes the UI for several seconds.**
`TournamentViewModel.FinishMatchAsync` used to call `State.SelectTournamentAsync(tournament.Id)`
after every match result, which reloads the *entire* tournament graph via
`TournamentRepository.GetByIdAsync`'s six-way `Include()` chain (Entrants, Tables, Matches x3,
Bracket.Nodes, RingGame.LedgerEntries, ChipGame.Entries) - a single-query LEFT JOIN across six
largely-unrelated sibling collections multiplies row counts together, so even a modest bracket
returns many thousands of duplicated rows to de-dupe client-side, and this ran synchronously on the
UI thread (SQLite has no true async I/O) on every single match finish. The only reason for the
reload was that a newly-materialized advancing `Match` (from `BracketGenerationService
.RecordMatchResult`) only has `Player1EntrantId`/`Player2EntrantId` set, not the
`Player1Entrant`/`Player2Entrant` navigation properties `MatchRowViewModel` reads names from.
Fixed by patching those two navigation properties in-memory from the already-loaded
`tournament.Entrants` collection, then calling `State.RebuildRounds()` directly off the in-memory
graph - the same pattern Ring Game/Chip Tournament already used for their own result-recording
commands. Also added `.AsSplitQuery()` to `GetByIdAsync` itself as defense-in-depth for its
remaining callers (opening/switching a tournament, deleting one), so that query no longer
cartesian-explodes either. No test count change (pure perf/plumbing fix, behavior unchanged).
Verified end-to-end: finished a semifinal match in a live 8-entrant Single Elimination bracket
("Full Bracket Verify SE8") - the bracket updated (winner correctly advanced to the Final round)
in ~0.5 seconds, down from several seconds of frozen UI.

v0.24 complete: **Chip Tournament runs on shuffled table rotation with win-rate tracking.**
`ChipGameEntry` gained a nullable `TableId` (mirrors `Match.TableId`). A new
`ChipGameService.ShuffleAndSeatPlayers` randomly orders active entrants into
`TournamentEntrant.SeedNumber` (same pattern as `BracketGenerationService.RandomDraw`); a new
static `ComputeTableBoard` replays `SeedNumber` + the game log into a `ChipTableBoard` (per-table
`Player1`/`Player2` seats + an ordered `NextUp` queue) - initial seeding takes entrants two at a
time per table in shuffle order, each recorded game keeps the winner seated and either eliminates
the loser or sends them to the back of the queue, vacancies refill from the queue table-by-table,
and once the queue is empty any tables left with a single occupant are consolidated together so
the board never stalls near the end of a tournament. `RecordGame` now takes a `tableId` and
validates the submitted outcome against who's actually seated there. `ComputeStandings` also now
tracks `MatchesWon`/`MatchesPlayed`/`WinPercentage` per entrant. UI: the old free-form winner/loser
dropdowns are replaced by a table-board of cards with per-seat "Wins" buttons, a "Shuffle & Seat
Players" button (disabled once any table game has been recorded), and a "Next Up" queue list on
the Tournament tab; the Display window mirrors the table board and Next Up queue read-only; the
standings grid gained Won/Win % columns. +14 Core tests (table-board walkthroughs including a
singles-consolidation endgame, seating-mismatch rejection, shuffle guards, legacy-entry handling,
win-rate math); 124 Core tests total.

v0.23 complete: **Modified Single Elimination now accepts any field of 8 or more** (was
multiple-of-8-and-power-of-2 only). Entrants are split into `ceil(count/8)` pods as evenly as
possible (`ModifiedSingleEliminationPodSizes` - e.g. 20 -> [7,7,6], 24 -> [8,8,8]); a partial pod
carries first-round byes placed by the 8-seed chart so they spread across its four round-1 matches
(never an all-bye "phantom" match, since every pod is >= 4). The reps stage was rebuilt (new
`BuildRepsStage`) as a proper seeded single-elim over the pod reps padded to the next power of two,
so a non-power-of-two pod count gives some reps a bye there too. All byes resolve through the same
`AdvanceInto` machinery from v0.22 (a shared `ResolveFirstRoundByes` now serves both formats). Full
pods keep the original draw-order round-1 pairing, so existing 8/16-entrant behavior and tests are
unchanged. +15 Core tests (pod-size splits + play-to-completion for 9,10,12,15,17,20,24,30); 159
total. Verified end-to-end: created a 20-entrant MSE (3 pods 7/7/6), its bracket rendered with a
first-round BYE in pod 0 and was operable.

v0.22 complete: **Double Elimination now accepts any entrant count >= 2** (was power-of-2 only) via
first-round byes. Introduced a first-class bye-slot concept on `BracketNode` (`Slot1IsBye`/
`Slot2IsBye`, + `SlotXResolved` helpers; new migration `AddBracketNodeSlotByes`): a slot is
resolved once it has an entrant OR is a bye. `AdvanceInto` resolves a node when a slot is set - two
entrants -> a scheduled match, one entrant + a bye -> a completed bye that advances, two byes -> a
phantom that propagates a bye onward. Double-elim pads to the next power of two; each winners-bracket
first-round bye advances its winner and drops a *bye* into the losers bracket (a bye has no loser),
which cascades (two byes meeting -> phantom). The propagation helpers now return every cascaded
Match. Single Elimination and the existing power-of-2 double-elim paths are unchanged. +9 Core tests
(play-through to completion for counts 2,3,5,6,7,9,11,13 + a size-3 structural check); 154 total.
Verified end-to-end: created & rendered a 6-entrant double-elim (seeds 1 & 2 drew byes, advanced to
WB round 2), migration applied cleanly to the real DB. **Modified Single Elimination byes are next.**

v0.21 complete: the Tournament tab's list now has a **Status** filter (All / In Progress /
Completed) above it. Filtering hides rows through the list's `ICollectionView` (the same view the
ListBox binds) without touching `State.Tournaments` or the current selection, and survives a reload.
Only In Progress and Completed occur in practice (a tournament goes straight to InProgress on
creation, Completed when it finishes), so those two plus "All" are the options. +4 App tests
(`TournamentStatusFilterTests`); 139 total. Verified in the app.

v0.20 complete: you can now delete a tournament from the Tournament tab. Select one in the picker
and click **Delete Tournament** (disabled until something is selected); a Yes/No confirmation runs
first (irreversible). New `ITournamentRepository.DeleteAsync(id)` loads the full owned graph and
`Remove()`s it so EF cascades children (entrants, tables, matches, bracket + nodes, prize places,
ring/chip detail rows) in the correct order despite the tournament's internal Restrict FKs - and
detaches them from the singleton context afterward. Players/Teams referenced by entrants are NOT
deleted. `TournamentViewModel.DeleteTournamentAsync` clears the active/selected tournament if it
was the one removed and refreshes the list. +2 Data tests (cascade-delete-keeps-players,
no-op-for-unknown-id); 137 total. Verified end-to-end in the app (deleted a real tournament, DB
orphan check clean).

v0.19.2 complete (UI): fixed "Create Tournament does nothing." The button always worked - its
`CreateTournamentCommand` sets a `StatusMessage` on both validation failure and success - but the
Tournament Settings tab had no element bound to `StatusMessage` (it never came along when the create
form was split onto its own tab in v0.15.1), so a rejected create (e.g. Double Elimination with a
non-power-of-2 entrant count) looked like a dead button. Added a status `TextBlock` directly beneath
the Create Tournament button. See NOTES.md.

v0.19.1 complete (UI): the Teams entrant checklist on the Tournament Settings tab now shows each
team's Division and/or Location next to its name when either is set (e.g. "Sharks (Div A · Corner
Pocket)"), mirroring how the individual-Player checklist shows a rating. Done via a new
`TeamSelectionItem.DisplayLabel` (the checkbox now binds to it instead of `Team.Name`); no behavior
change. +5 App tests (35 total in that project).

v0.19 complete: player and team create/edit now happen in a dedicated modal editor window instead
of an inline details panel. Both the Players and Teams tabs now have a **New / Edit / Delete**
toolbar above a full-width grid (the old right-hand Details panel is gone). New/Edit open a small
pop-up (`PlayerEditorWindow` / `TeamEditorWindow`) that validates on Save and only closes when the
input is valid, showing errors inline in red otherwise; double-clicking a row also opens Edit.
Delete supports multi-row selection (grids are `SelectionMode="Extended"`) and always asks for
confirmation first. A player/team still entered in a tournament is protected from deletion (the
entrant FK is `DeleteBehavior.Restrict`) — the repositories gained `DeleteAsync` +
`IsReferencedAsync`, and blocked records are named in the status line. +8 App tests (30 total in
that project) covering create/update/multi-delete/reference-blocking and both editors' validation.
Verified end-to-end in the app: created "Modal Tester" via the modal, saw empty-form validation,
deleted it through the confirmation prompt, and confirmed the Teams tab mirrors the same flow.

v0.18 complete: the Tournament Settings tab has a new filter panel to the right of the Entrants
checklist - name search + rating min/max for individual Players, name search + Division/Location
drop-downs for Teams. Filtering hides rows via a live `ICollectionView`, it never touches
selection state. Found and fixed a real bug along the way: the Division/Location `ComboBox`es
went silently blank/empty because rebuilding their `ItemsSource` list reset `SelectedItem` to
null, which then excluded every team from the filter - see NOTES.md.

v0.17 complete: on the Tournament Settings tab, the Entrants panel now stretches to the
bottom of the window and resizes with it (the list scrolls internally instead of using a
fixed pixel height). Each Player entrant's checklist label now shows their rating for
whichever system "Seed by rating" currently has selected (e.g. "Alice Anderson (Fargo:
700)"), and that same rating shows next to each player in the bracket - both the operator's
Tournament tab and the read-only Display window - for any tournament actually seeded by a
rating (not shown for random-draw Modified Single Elimination or Team tournaments).

v0.16 complete: Teams now have two new optional fields, **Division** (a short
number/alphanumeric code) and **Location** (the pool hall the team plays out
of), editable on the Teams tab and shown as columns in the Teams grid. New EF
Core migration (`AddTeamDivisionAndLocation`); the 44 teams already in the dev
test data were backfilled with plausible values.

v0.15.1 complete: on the Tournament Settings tab, the Entrants picker (Players or Teams,
whichever applies) now sits in its own column to the right of the create-tournament form
instead of stacked underneath it, and the "Appearance" blurb about following the Windows
light/dark theme has been removed from the tab entirely (still true, just no longer worth a
paragraph on a settings screen with nothing to configure).

v0.15 complete: the whole bracket tree (every round, every format) now renders
from the moment a tournament is created, with "TBD" placeholder boxes that
fill in with real names as entrants advance, instead of a round only
appearing once every match in it is playable. Double Elimination's Grand
Final and Modified Single Elimination's cross-pod Final stage now render as
trailing columns inside the "Winners Bracket" section instead of their own
separately-labeled band.

v0.14.1 complete: the main tab selectors (Players/Teams/Tournament/Tournament
Settings) now look like a row of separate buttons instead of flat text in a
strip.

v0.14 complete: entry fees, a host cut, and place-based prize payouts.
Single/Double/Modified Elimination, Round Robin, and Chip Tournament all get
a per-entrant entry fee, a host fee percentage, and any number of payout
places with percentages of the prize pool (must sum to 100%). Chip
Tournament's old fixed-dollar buy-in/1st/2nd/3rd payouts are gone, replaced
by this generic system. Ring Game is unchanged (its own buy-in/per-ball-payout
model, no discrete finishing order).

v0.13 complete: a new Modified Single Elimination format (APA's format:
entrants are split into 8-entrant pods, each running a shortened
double-elimination-style ladder down to 2 "reps," which then feed a plain
single-elimination stage with no further consolation chances). Available to
both Players and Teams, like Single/Double Elimination.

v0.12 complete: a new Teams tab (name-only roster) and a per-tournament "Use
Teams" toggle so Single Elimination and Double Elimination can be run with
Team entrants instead of individual Players. Round Robin, Ring Game, and
Chip Tournament remain individual-players-only.

v0.11 complete: players can be added to a tournament after creation (while
still pre-play), every non-Ring-Game format now requires a table count at
creation, and matches have separate Start/Finish steps with a live per-match
timer instead of a single Report button.

v0.10.1 complete: reorganized the tournament tabs. The "Settings" tab is
renamed "Tournament Settings" and now hosts the whole create-tournament form
(name, game, format, seed-by-rating, ring/chip options, entrant selection, and
Create) that used to sit in the Tournament tab's left column. The Tournament
tab's left column is now just the tournament picker (with a hint pointing to
Tournament Settings for creation); its right side still operates the selected
tournament (tables, bracket, standings, ring/chip controls). App Appearance
note stays at the bottom of Tournament Settings.

v0.10 complete: removed the in-app color schemes (Green/Red/Blue/Grey) - the
app now has a single neutral palette and simply inherits the Windows light/dark
mode, tracked live. The Settings tab's color swatches are gone, replaced by a
short note that appearance follows Windows.

v0.9.1 complete: every main tab now scrolls, so nothing is unreachable at
smaller window sizes - the Players editor column, the Tournament create-form
panel, and the Settings pane scroll vertically; the players grid and the
tables row scroll horizontally.

v0.9: the chip tournament - the last unimplemented format. Every
player buys in (funding a pot) and starts with a set number of chips; the
operator logs ad-hoc "winner beat loser" games and the loser drops a chip
(lives rule - the winner is unchanged). A player at 0 chips is out; the last
player holding a chip wins. Live standings show chips, finishing places (as
players are knocked out), and the configured 1st/2nd/3rd payouts. The
read-only Display window mirrors the standings board.

v0.8.1: seed numbers now show on every bracket box, and the
operator's Tournament tab uses the same live bracket tree as the Display
window (with editable boxes - inline score inputs + table picker + Report
on the live match). Shared bracket templates now live in
Themes/BracketTemplates.xaml so both windows render from one source.

v0.8: the read-only Display window renders a proper live bracket tree
(styled after digitalpool.com) instead of flat round columns - round
columns left-to-right, each match centred between its two feeder matches,
elbow connectors, winner rows highlighted, and winners/losers/grand-final
sections for double elimination.

## Next steps

After v0.70, in value order (the four v0.70 items are done):

- [x] **Export/print** (done in v0.71): CSV/HTML of the final results, standings and round table
  sheet, plus the real event date the exports print.
- [x] **"Running late" pacing on the Display** (done in v0.72): the event's own average match time,
  matches left across the tables, the projected finish, and - for a published round - how far past its
  sudden-death time the round is projecting. The same release let a running or completed event's date
  be corrected from the Tournament tab without rebuilding the bracket.
- [x] **Archive instead of permanent delete** (done in v0.73): a flag on the tournament row keeps the
  bracket and every result in place while hiding the event from the working list, with an Archived
  status filter and a Restore that puts it back unchanged.
- [x] **Assign a round's tables in one action** (done in v0.74): *Assign tables* on the round table
  sheet fills every match still to start with a free table in match order, under the same
  `TableAssignmentService` rule, and saves the batch once.
- [x] **Duplicate a tournament as next week's setup** (done in v0.75): Duplicate copies the setup,
  money rules and roster and draws a fresh bracket or schedule - no matches, results, entry money or
  published round starts.
- [x] **Next Up on the bracket Display** (done in v0.76): a strip of the matches ready to start, in
  play (or printed match-number) order with round and picked table, capped at six with an "and N more"
  count.
- [x] **Per-table history** (done in v0.77): an Export section listing each table's matches run,
  average match length and reopened (disputed) results, from `Match.TableId` and the new
  `Match.ReopenCount`.
- [x] **Cross-tournament player history** (done in v0.78): a Players-tab season drill-down - the
  player's attendance, record and standing, the season standings, and a head-to-head line per
  opponent, read from `TournamentEntrant` and the Match rows without touching the open event.
- [x] **Lock a completed tournament** (done in v0.79): a `Tournament.IsLocked` flag, offered only
  once the event is Completed, that refuses every result and record write until it is explicitly
  unlocked, with the buttons and the board following the flag.
- [x] **Repair takes its own backup** (done in v0.83): Repair all copies the database before its first
  change and shows the file, so a wrong repair is undone on the spot instead of from the startup copy.
- [x] **Repair copy kept until close** (done in v0.84): the twelve-copy clean-up skips a repair's copy
  for the rest of the run, so the undo cannot be pruned away before the app closes.
- [x] **Status check narrowed** (done in v0.82): the status rule only moves a status forward, so a
  status ahead of the matches (or old data without timestamps, or a stray match) is never "repaired".
- [x] **Data-integrity check** (done in v0.81): Backups → Check data scans every tournament for a
  table held by two unfinished matches, a match finished before its feeder, and a status that
  disagrees with the matches, and offers the obvious repair. Locked tournaments are left alone.
- [x] **Update check** (done in v0.80): one request at startup for the latest published GitHub
  release, compared with the build's own `<Version>`; a newer one puts "Update vX available" in the
  header and opens its page, while being offline or having no release stays silent.
- [ ] **Data-integrity check** - two unfinished matches on one table, a match whose feeder never
  finished, a status mismatch - with the obvious repair offered. v0.65-v0.67 shipped three table-rule
  bugs, so old databases can still hold their leftovers.
- [ ] **Restart/resume note** - in-progress matches already persist, but reopening a tournament says
  nothing about the matches it found still on tables.
- [ ] **Skill-based race-to** for APA handicap play (a per-league rule table first).
- [ ] **Real-picker UI regression test**, so a drop-down commit can't silently undo a pick again (the
  v0.65/v0.66 trap) without a windowed test noticing.
- [x] **Duplicate player merge** (done in v0.85): Players → Merge… moves every tournament entry of
  the removed row to the kept one, fills blank ratings, and deletes the removed row; an event that
  holds both rows keeps both and is named.
- [ ] **Per-tournament audit trail** (started, finished, table moved, score corrected, withdrawn) for
  disputes and for a printable report.

- [x] Auto-clear the Display window when no tournament is selected / the shown one is deleted
  (done in v0.33.1). Investigation found the **bracket itself already cleared** on both windows
  (confirmed live via `PrintWindow`, which renders an occluded window — the tournament screen and
  the Display bracket both collapse on delete and when nothing is selected). The real leftover was
  the Display window's **"Now Playing" section**, which was always visible and lingered over an
  empty body when no tournament was active. Fixed by gating that section on a new
  `DisplayWindowViewModel.HasActiveTournament` flag, and adding `FallbackValue='No tournament
  selected'` to the header (its `TargetNullValue` never fired because the whole `ActiveTournament`
  source is null — a broken path uses `FallbackValue`, not `TargetNullValue`). The Display window
  now falls back to a clean "No tournament selected" header with nothing else shown.
- [x] Modal editor windows + New/Edit/Delete toolbars with confirmed, multi-row,
  reference-protected deletion for Players and Teams (done in v0.19).
- [ ] Deletion is blocked (not cascaded) for a player/team entered in any
  tournament, and there's no UI to see *which* tournament is holding a record —
  the status line just names the blocked record. A "used in N tournaments" hint
  or a force/detach option could come later.
- [ ] **Manual UI testing of v0.14** (entry fees/host cut/prize payouts) - no
  UI-automation tool was available when it shipped, so the create-tournament
  flow, live total/percentage hints, and the Prize Payouts panel were never
  click-tested end-to-end. Create a tournament with an entry fee and a few
  payout places, confirm the live hints behave, and check the Prize Payouts
  panel on a completed bracket with a tied place.
- [x] Entry fee, host cut, and place-based prize payouts (done in v0.14).
- [ ] Elimination-bracket payouts beyond 1st/2nd (champion/runner-up, always
  exact) use a win/loss-record heuristic to group tied places (e.g. two
  semifinal losers tied for 3rd-4th) rather than exact bracket-depth
  traversal - documented simplification, see NOTES.md.
- [ ] Ring Game intentionally has no entry-fee/prize-payout UI - it keeps its
  own buy-in + 5-ball/9-ball payout fields, since it has no discrete
  finishing order to pay places against.
- [ ] No way to edit a tournament's entry fee/host fee/prize places after
  creation, same as Ring/Chip Tournament's existing buy-in fields - it's a
  create-time-only configuration.
- [x] Modified Single Elimination format (done in v0.13).
- [ ] Modified Single Elimination currently requires an entrant count that's a
  multiple of 8 and a power of 2 (8, 16, 32, 64...) - partial pods and byes
  within a pod are not supported yet, same kind of scope-cut Double
  Elimination shipped with.
- [x] Teams tab + Team entrants for Single/Double Elimination (done in v0.12).
- [ ] Teams are name-only by design (no player roster/membership) - there is
  no way to see which players make up a team, and no per-player stats roll
  up through team results.
- [x] Add-players-after-creation, required table counts, match Start/Finish +
  timer (done in v0.11).
- [x] Chip Tournament now uses its allocated Tables (done in v0.24): players are
  shuffled and seated in rotation, with winner-stays/next-up-in dynamics. Ring
  Game still doesn't use Match/Table at all - Start/Finish/timer still only
  applies to Single/Double Elimination and Round Robin.
- [ ] Add-player-after-creation is pre-play-only for every format (locked once
  any match/game has been played) - no support yet for adding players
  mid-tournament even where a format could technically tolerate it (e.g. Ring
  Game's rotation, round robin's schedule).
- [x] Scrollbars on every main tab (done in v0.9.1).
- [ ] All five formats are now implemented (single/double elim, round robin,
  ring game, chip tournament). No unimplemented format remains.
- [ ] Chip-tournament follow-ups: an undo/correction control for a mis-recorded
  game (the ledger already supports it - only the UI is missing); optionally
  enforce that payouts don't exceed the pot; a game-history/log view. Table
  rotation (v0.24) has no anti-rematch rule - if only one player is waiting,
  they can immediately rematch the table they just left; documented as a known
  simplification in NOTES.md rather than fixed.
- [ ] Ring game follow-ups: rebuys / adding a waiting player into a vacated
  spot mid-session (deferred from 0.7; rotation is fixed for now), and
  optional per-rack pot-distribution rules (pay-the-breaker, etc.).
- [ ] Bracket-display follow-ups: connectors converging into the grand final
  render as long verticals from the LB final (works, but could be prettier);
  irregular losers-bracket fan-in rounds fall back to even spacing with no
  connectors; consider seed numbers / match numbers on each box.

## Change log

## v0.24 — 2026-07-09

- **Chip Tournament now runs on table rotation instead of free-form ad-hoc games.**
  `ChipGameEntry.TableId` (nullable `Guid`, FK to `Table`, restrict-delete) records which table each
  game was played at; legacy entries with no table still count toward chip loss and win/loss
  tallies but don't participate in seating.
- **`ChipGameService.ShuffleAndSeatPlayers`** randomly orders the still-active entrants into
  `TournamentEntrant.SeedNumber` (same `Random.Shared.OrderBy` pattern as
  `BracketGenerationService.RandomDraw`). Callable any time before the first table-tracked game -
  including to re-shuffle or pick up a late-added table - but throws once any recorded entry has a
  `TableId`. A tournament with only legacy (pre-feature) table-less games can still shuffle once and
  adopt table rotation going forward.
- **`ChipGameService.ComputeTableBoard`** (static, pure - recomputed from scratch every call, never
  stored) replays the shuffle order and the game log into a `ChipTableBoard`: each table's current
  `Player1`/`Player2` seats, and an ordered `NextUp` queue. Initial seeding takes two entrants per
  table in shuffle order (leftovers queue up); each recorded game keeps the winner seated, and
  either eliminates the loser or sends them to the back of the queue; vacancies refill from the
  queue table-by-table; once the queue is empty, any tables left with exactly one occupant are
  paired together (earlier table keeps the match, later table goes idle) so the board can't stall
  near the end of a tournament when the table count doesn't evenly divide the surviving field.
  Known simplification: no anti-rematch rule, so a lone waiting player can immediately rematch the
  table they just left if no one else is free (documented in NOTES.md).
- **`RecordGame`** now takes a `tableId` and validates the submitted (table, winner, loser) against
  who's actually seated there via `ComputeTableBoard`, rejecting a stale/mismatched click with a
  friendly message instead of corrupting the log.
- **`ComputeStandings`** gained `MatchesWon`/`MatchesPlayed`/`WinPercentage` per entrant, tallied
  from the same game-log replay used for chip counts and finishing places.
- **UI**: the Tournament tab's Chip Tournament panel replaces the old winner/loser dropdowns with a
  table-board of cards (each seat shows the player and a "Wins" button), a "Shuffle & Seat Players"
  button (hidden once rotation has started), and a "Next Up" queue list; the standings grid gained
  "Won" and "Win %" columns. The Display window mirrors the table board and Next Up queue read-only,
  and the per-player summary cards now include the win/loss record.
- +14 Core tests (table-board initial seeding, a full walkthrough exercising cross-table rotation
  and the singles-consolidation endgame, seating-mismatch rejection, shuffle guards including the
  legacy-adoption path, legacy null-table entries, win-rate math); 124 Core tests total. Data.Tests'
  chip persistence test extended to add a table and pass `tableId` through every `RecordGame` call,
  plus a `TableId`-survives-reload assertion.

## v0.23 — 2026-07-08

- **Modified Single Elimination accepts any field of 8+** (previously multiple-of-8-and-power-of-2).
  The field splits into the fewest pods that keep each pod <= 8, as evenly as possible
  (`ModifiedSingleEliminationPodSizes`: 20 -> [7,7,6], 12 -> [6,6], 24 -> [8,8,8]); every pod is
  therefore >= 4.
- **Partial pods carry first-round byes**, placed via the standard 8-seed chart so a pod's byes
  spread one-per-match across its four round-1 matches (no all-bye "phantom" match). Full pods keep
  the original draw-order pairing, so existing 8/16-entrant tests and behavior are untouched.
- **New `BuildRepsStage`** builds the cross-pod stage as a seeded single-elimination over the pod
  reps (Final side, round 2+), padded to the next power of two - so a non-power-of-two pod count
  gives some reps a bye in the first reps round. `BuildWinnersRounds2AndUp` now numbers rounds from
  its input round's number (so the reps stage can sit above the pods' Final round).
- All byes resolve through v0.22's `AdvanceInto`; the bye-resolution loop was extracted to a shared
  `ResolveFirstRoundByes` used by both double elimination and the MSE pods.
- +15 Core tests: `ModifiedSingleEliminationPodSizes` splits (8/9/12/15/16/17/20/24) and a
  play-to-completion sweep for 9, 10, 12, 15, 17, 20, 24, 30 (asserts each pod contributes exactly
  2 reps, the tournament finishes, and no scheduled matches linger). Existing size-8/16 shape and
  prize-payout tests still pass. 159 tests total, solution green, 0 warnings.
- Verified end-to-end in the app: created a 20-entrant Modified Single Elimination (3 pods of
  7/7/6); its bracket rendered with a first-round BYE in pod 0 (top seed advanced to Winners Round
  2) and real matches with Start buttons; deleted it afterward (0 orphaned rows).

## v0.22 — 2026-07-08

- **Double Elimination supports any entrant count >= 2** (previously power-of-2 only), via
  first-round byes on the top seeds - the same idea Single Elimination already used, now carried
  through the losers bracket too.
- **New bye-slot model on `BracketNode`:** `Slot1IsBye`/`Slot2IsBye` (migration
  `AddBracketNodeSlotByes` - two additive bool columns, default false) plus `Slot1Resolved`/
  `Slot2Resolved` (ignored, computed). A slot counts as resolved once it holds an entrant or is a
  known bye. The new `AdvanceInto` resolves a node the moment a slot is set: two entrants -> a
  Scheduled match; one entrant + a bye -> a Completed bye match whose winner advances immediately;
  two byes -> a phantom node that hosts no match but propagates a bye onward. A node still missing
  a slot yields nothing, so round-2+/losers nodes never auto-complete early.
- **Double-elim generation** pads to the next power of two, then a resolution pass advances each
  winners round-1 bye winner and drops a *bye* into the losers bracket where that (non-existent)
  loser would have gone; `AdvanceInto` cascades it (two byes meeting collapse to a phantom that
  passes the bye on). The propagation helpers (`PropagateWinner`/`PropagateLoser` + new
  `PropagateWinnerBye`/`PropagateLoserBye`) now return `List<Match>` so every cascaded match is
  reported for change-tracking. `RecordMatchResult` collects them all.
- Single Elimination and the existing exact-power-of-2 double-elim behavior are unchanged
  (verified by the existing size-4/size-8 play-through tests).
- +9 Core tests (`DoubleEliminationBracketTests`): a lower-seed-always-wins play-through to
  completion for entrant counts 2, 3, 5, 6, 7, 9, 11, 13 (asserting the tournament finishes, no
  scheduled matches linger, and the top seed never loses), plus a size-3 structural check that the
  bye's losers-bracket slot is itself flagged a bye. 154 tests total, solution green, 0 warnings.
- Verified end-to-end in the app: the `AddBracketNodeSlotByes` migration applied to the real dev DB
  with no errors and existing data intact; created a 6-entrant Double Elimination and its bracket
  rendered with seeds 1 and 2 taking first-round BYEs and advancing to WB Round 2; deleted it
  afterward (0 orphaned rows).

## v0.21 — 2026-07-08

- **Status filter on the Tournament tab's list.** A **Status** drop-down (All / In Progress /
  Completed) above the tournament picker. Implemented with the same live-`ICollectionView` approach
  as the entrant filters: `TournamentViewModel` gets the default view of `State.Tournaments`, sets a
  `FilterTournament` predicate keyed off a new `TournamentStatusFilter` property, and `Refresh()`es
  on change. Filtering only hides rows - it never trims `State.Tournaments` or clears the current
  selection, and it re-applies automatically after a reload (e.g. following a delete).
- Only In Progress and Completed statuses occur in real data (creation goes straight to InProgress,
  finishing to Completed; Setup/Cancelled are never persisted), so the filter offers those two plus
  an "All" pass-through. Exposed `TournamentsView` for testing, mirroring `EntrantCandidatesView`.
- +4 App tests (`TournamentStatusFilterTests`): All shows 3, In Progress shows 2, Completed shows 1,
  and the filter survives a reload then reverts on All - all asserting `State.Tournaments` itself is
  never trimmed. 139 tests total, solution green, 0 warnings.
- Verified in the running app: the Status drop-down showed All/In Progress/Completed; selecting
  Completed emptied the list (all current tournaments are In Progress) and All restored all three.

## v0.20 — 2026-07-08

- **Delete a tournament from the Tournament tab.** Added a **Delete Tournament** button beneath the
  tournament picker, enabled only when one is selected (`NotNullToBoolConverter`). Clicking it
  confirms via a Yes/No dialog (in `MainWindow.xaml.cs`, matching the player/team delete pattern),
  then calls `TournamentViewModel.DeleteTournamentAsync`, which deletes the tournament, resets the
  active/selected tournament if it was the one removed (tearing down the bound bracket/tables), and
  refreshes the picker with a "Deleted tournament '...'." status.
- **`ITournamentRepository.DeleteAsync(Guid)`** loads the full owned graph via `GetByIdAsync` (so
  every child is tracked) then `Remove()` + `SaveChanges`. EF then orders the cascade correctly
  across the tournament's internal Restrict FKs (Match→Entrant/Table, BracketNode→Match) - a raw
  single `DELETE` relying on SQLite's own ON DELETE CASCADE could hit those in the wrong order.
  Remove()+SaveChanges also detaches the deleted entities from the singleton `DbContext`. Players
  and Teams referenced by the entrants are left intact (their entrant FK is Restrict, but the
  entrant rows themselves are the tournament's own children and go with it).
- Two new Data tests (`TournamentDeletionTests`): a full single-elimination tournament (bracket,
  matches, nodes, tables, entrants) deleted on a shared context that first eager-loaded it,
  asserting all owned rows gone and all 4 players kept; plus a no-op-for-unknown-id case. 137 tests
  total, solution green, 0 warnings.
- Verified end-to-end in the app: selected a tournament, got the confirmation dialog, deleted it,
  saw it leave the list with the status message, and confirmed via a direct SQLite query that zero
  orphaned entrants/matches/tables/bracket-nodes remained and the player/team rosters were untouched.

## v0.19.2 — 2026-07-08 (UI)

- **Fixed "Create Tournament does nothing."** The button (`CreateTournamentCommand`, a plain
  always-enabled `[RelayCommand]`) was firing and setting `StatusMessage` for every validation
  outcome, but the Tournament Settings tab had no element bound to `StatusMessage` - so both
  rejections (e.g. Double Elimination with a non-power-of-2 count, <2 entrants, prize % ≠ 100) and
  the success confirmation rendered nowhere, making the button look dead. Root cause: the status
  line wasn't carried over when the create form moved to its own tab in v0.15.1.
- **Fix:** added a `StatusMessage`-bound `TextBlock` directly beneath the Create Tournament button
  (visible only when non-empty, via `NonEmptyToVisibilityConverter`). No logic change - purely a
  missing feedback surface. See NOTES.md.
- Verified in the running app: clicking Create with an empty form now shows "Enter a tournament
  name." under the button, and a valid create shows "Created '...' with N entrants." then clears
  the form. Solution green, 0 warnings (no test change - XAML display binding only).

## v0.19.1 — 2026-07-08 (UI)

- **Team Division/Location shown in the entrant checklist.** On the Tournament Settings tab, with
  **Use Teams** checked, each team's checkbox label now appends its Division and/or Location in
  parentheses when set - "Sharks (Div A · Corner Pocket)", "Sharks (Div A)", or "Sharks (Corner
  Pocket)" - and is just the plain name when neither is set. Implemented as
  `TeamSelectionItem.DisplayLabel` (parallel to `PlayerSelectionItem.DisplayLabel`); the checklist
  `CheckBox` binds to `DisplayLabel` instead of `Team.Name`. Presentation-only, no logic change.
- +5 App tests (`TeamSelectionItemTests`) covering name-only / division-only / location-only /
  both / whitespace-ignored. 35 tests in the App project; solution green, 0 warnings.
- Verified in the running app: with Use Teams checked, the Teams entrant list showed "My Bad (Div
  684 · Mad Hippo)" etc.

## v0.19 — 2026-07-08

- **Player/Team management moved to modal editors with New/Edit/Delete toolbars.** Both the
  Players and Teams tabs dropped their inline right-hand "Details" panel. Each tab is now a
  full-width grid with a **New / Edit / Delete** button row above it:
  - **New** and **Edit** open a small modal window (`PlayerEditorWindow` / `TeamEditorWindow`,
    each bound to the existing `PlayerEditorViewModel` / `TeamEditorViewModel`). The editor
    validates on **Save** via the new `TryValidate()` (wrapping the existing
    `PlayerValidator`/`TeamValidator`) and only closes with `DialogResult == true` when valid,
    otherwise it shows the errors inline in red and stays open. **Cancel** / close discards.
    Double-clicking a grid row also opens Edit for that row.
  - **Delete** works on the current multi-selection (grids set `SelectionMode="Extended"`), always
    prompts a Yes/No confirmation first (deletion is irreversible), and reports the outcome in the
    status line.
- **Deletion is reference-protected.** The entrant foreign key is `DeleteBehavior.Restrict`, so a
  player/team still entered in any tournament can't be deleted. `IPlayerRepository`/
  `ITeamRepository` gained `DeleteAsync` + `IsReferencedAsync(id)`; `MainWindowViewModel.Delete*`
  skips referenced records and names them ("Could not delete X - still entered in a tournament.")
  rather than letting the DB throw.
- New `NonEmptyToVisibilityConverter` shows the editors' inline error line only when there's a
  message.
- +8 App tests (`PlayerTeamManagementTests`): create/update persistence, multi-row delete,
  reference-blocked delete for both players and teams, and both editors' `TryValidate`. 30 tests in
  the App project; whole solution green, 0 warnings.
- Verified end-to-end in the running app: opened **New Player**, saw empty-form validation
  ("First/Last name is required" in red), created "Modal Tester" (appeared in the grid, status
  "Added Modal Tester."), deleted it through the confirmation prompt (status "Deleted 1
  player(s)."), and confirmed the Teams tab shows the same toolbar and opens the New Team modal.

## v0.18 — 2026-07-08

- **Entrant filtering on the Tournament Settings tab.** A new filter panel sits to the right of
  the Entrants checklist, one variant for individual Players and one for Teams (same
  mutually-exclusive visibility as the checklists themselves):
  - Players: search by name (substring, case-insensitive) plus a min/max range on whichever
    rating system "Seed by rating" currently has selected - players with no rating in that
    system are hidden while a range filter is active.
  - Teams: search by name plus **Division** and **Location** drop-downs populated from the
    distinct values actually present on the Team roster (plus a leading "(All)" option).
  - Filtering hides rows via each checklist's `ICollectionView.Filter` - it never removes items
    from the underlying `ObservableCollection` or touches `IsSelected`, so a filtered-out
    entrant's selection survives clearing/changing the filter.
  - `SeedingService.GetRatingValue(Player?, RatingSystem)` (Core) centralizes reading a player's
    numeric rating for a system, used by both the seeding order and the new range filter.
- **Bug found and fixed**: the Division/Location filter drop-downs came up completely blank and
  filtered out every team. Root cause: rebuilding `AvailableDivisionFilters`/
  `AvailableLocationFilters` (`.Clear()` then re-`.Add()`) fires a collection Reset, which WPF's
  `ComboBox` responds to by resetting its own `SelectedItem` to `null` - silently pushing `null`
  into the bound filter property, which then excluded every team since `null` never matches a
  real division/location. Fixed by re-asserting the "(All)" default after every reload. Caught by
  manual UI testing, not the unit tests (a headless test never exercises a real `ComboBox`'s
  selection-reset behavior) - see NOTES.md for the general lesson.
- 5 new tests (SeedingService, plus a new `EntrantFilteringTests` file exercising the live
  `ICollectionView` filters against a real SQLite-backed `TournamentViewModel`) - 121 total, all
  passing, 0 warnings.
- Manually verified in the running app: player name search, rating range, team name search, and
  the Division filter all narrow the checklist correctly without losing existing checkmarks.

## v0.17 — 2026-07-08

- **Entrants panel resizes with the window.** The Tournament Settings tab's layout changed from
  a single auto-height `ScrollViewer` to a `Grid` with a `*`-height row, so the Entrants
  column stretches down to the bottom of the app and grows/shrinks as the window resizes; the
  `ListBox` itself (no longer a fixed `Height="200"`) scrolls internally once it has more
  entries than fit. The create-tournament form column keeps its own internal scrollbar for
  short windows.
- **Entrant/bracket rating display.** Added `SeedingService.GetRatingDisplay`/`GetRatingLabel`
  (Core) so a Player's rating for a given `RatingSystem` can be read and labeled from one place.
  `PlayerSelectionItem.DisplayLabel` (Tournament Settings' checklist) now appends the entrant's
  rating for whichever system "Seed by rating" currently has selected, updating live as that
  dropdown or the format/Use Teams checkbox changes; `MatchRowViewModel`/`PlayerLineViewModel`
  carry the same rating (via the tournament's `SeedingRatingSystem`) into both the operator's
  editable bracket and the read-only Display window's bracket. `SeedingRatingSystem` is now only
  stamped onto a tournament when it's actually used to seed (Single/Double Elimination, Round
  Robin) - left null for Ring Game, Chip Tournament, and Modified Single Elimination's random
  draw, so no stale/misleading rating shows for those.
- 10 new tests (SeedingService rating helpers, MatchRowViewModel rating display, a new
  PlayerSelectionItemTests file) - 114 total, all passing, 0 warnings.
- Manually verified in the running app: resized the Tournament Settings window from maximized
  down to a small window and confirmed the Entrants list resizes correctly with internal
  scrolling; switched "Seed by rating" between Fargo/TAP/APA 8-Ball/APA 9-Ball and confirmed
  every entrant's checklist label updated live; created a Fargo-seeded Single Elimination
  tournament and confirmed the Fargo rating appears next to each player in both the operator's
  bracket and the Display window's bracket.

## v0.16 — 2026-07-08

- Added `Division` and `Location` (nullable strings) to the `Team` entity, editable from the
  Teams tab's detail panel and shown as new columns ("Division", "Location") in the Teams grid.
  Division is meant as a short code (e.g. "1" or "A"); Location is the name of the pool hall the
  team plays out of. Neither field participates in seeding/scheduling - informational only.
- New migration `AddTeamDivisionAndLocation` adds the two nullable `TEXT` columns to `Teams`; no
  data loss, existing rows just get `NULL` until edited.
- Manually verified in the running app: both new fields show in the grid and round-trip correctly
  through the detail panel's Save/select flow.
- Backfilled the 44 teams already in the dev test data with a division (cycling "1"-"4"/"A"-"C")
  and a location (cycling through a dozen pool-hall names) via a one-off script against the
  repositories - not part of the app itself, just dev-environment test data.

## v0.15.1 — 2026-07-08 (UI)

- Tournament Settings tab: the Entrants list (Players or Teams, whichever the tournament format/
  toggle calls for) now lays out in its own column to the right of the create-tournament form via
  a two-column `Grid`, instead of stacked below the form fields inside the same narrow column.
- Removed the "Appearance" heading and its explanatory paragraph about following the Windows
  light/dark theme - correct but not worth space on a settings screen with nothing to configure.
- Manually verified in the running app: Players entrants render at right for the default
  (non-team) form, and toggling "Use Teams" swaps in the Teams entrants list in the same spot.

## v0.15 — 2026-07-08

- **Whole bracket tree visible from tournament creation.** Previously a round only appeared once
  every match in it had "materialized" (both slots known), so a fresh 8-player bracket showed
  only Round 1 - the Quarterfinal/Semifinal/Final columns popped into existence one at a time as
  the tournament progressed. `BracketNode` already exists for every round of the entire tree
  upfront (created by `BracketGenerationService` at tournament creation) - only `Match` rows are
  lazily materialized once both slots resolve. The gap was purely in the App layer, which threw
  away any node whose `Match` hadn't materialized yet before it reached the view models. No
  Core/database change was needed.
- `MatchRowViewModel.Match` is now nullable; a new constructor represents a bracket slot with no
  materialized match yet, showing whichever entrant(s) have already arrived via a prior round's
  result and "TBD" for the rest (never "BYE" - a placeholder is never a legitimate bye, since
  Round 1's byes are always resolved immediately and every later-round/Grand-Final node always
  needs two real winners to arrive). `TournamentStateService.RebuildRounds` no longer filters out
  nodes without a `Match`, resolving placeholder names against `tournament.Entrants` (always
  fully loaded, unlike `Match.Player1Entrant`/`Player2Entrant` navigation). Every existing
  read-only/editable card template needed **zero XAML changes** - `IsStartable`/`IsInProgress`/
  `IsComplete` all naturally evaluate false for a placeholder, so it renders as a plain "TBD vs
  TBD" box with no Start/Finish controls, exactly matching the existing pending-match look.
- **Grand Final and Modified Single Elimination's cross-pod Final stage now render inside the
  Winners Bracket section** rather than their own band. Double Elimination's Grand Final already
  had no separate section label (just needed to keep working once its placeholder always exists
  from creation); Modified Single Elimination's cross-pod stage previously got its own "Final
  Rounds" band stacked below Losers Bracket - `BracketLayoutBuilder` now lays it out as trailing
  columns in the same band as Winners, right after the last Winners column.
- Tests: 104 pass (91 Core + 2 Data + 11 App, up from 98 total) - new
  `BracketFullVisibilityTests` (real-SQLite, same pattern as `TournamentEntrantAdditionTests`)
  proves the Final round shows "TBD vs TBD" before Round 1 is played and fills in real winner
  names after; new `MatchRowViewModelTests` cover the placeholder constructor (TBD not BYE for
  unresolved slots, one-slot-resolved, all match-state properties false); new
  `BracketLayoutBuilderTests` case proves a `BracketSide.Final` round list lays out inside the
  Winners band with no separate "Final Rounds" section label.
- Verified end-to-end in the running app: created a fresh 8-entrant Single Elimination
  tournament and confirmed Round 1/Semifinals/Final all render immediately (the bye winner
  already showing in the Semifinal slot), played a Round 1 match and watched its Semifinal slot
  fill in with the real winner's name while Final stayed "TBD vs TBD"; opened an existing Double
  Elimination tournament and confirmed the Grand Final box (TBD vs TBD, connected to both the WB
  Final and LB Final) sits beside the Winners band with no separate section label; opened a
  completed Modified Single Elimination tournament and confirmed its Semifinals/Final columns
  render under the "Winners Bracket" label rather than a separate "Final Rounds" band.

## v0.14.1 — 2026-07-08 (UI)

- The main tab selectors (Players/Teams/Tournament/Tournament Settings) now
  look like a row of separate buttons - rounded, bordered chips with spacing
  between them - instead of flat text sitting directly on the window,
  matching the app's existing Button look. The selected tab fills with
  `AccentPrimaryBrush` like a pressed/primary button; unselected tabs use the
  neutral `ControlBackgroundBrush` control surface. `Themes/Generic.xaml`'s
  `TabItem` style gained a full `ControlTemplate` (replacing the previous
  flat-strip template) plus a `HeaderTemplate` so the header text keeps its
  own real `Foreground` local value rather than losing to the implicit
  `TextBlock` style, same pattern already used for `Button`.
- Real bug caught and fixed during that work (see NOTES.md): the header text
  fix was first written as a `ContentTemplate` Setter, which - because the
  template's `ContentPresenter` uses `ContentSource="Header"` - actually
  overrides each tab's *page* content instead (via `TabControl`'s
  `ContentSource="SelectedContent"` auto-binding to the selected TabItem's
  `ContentTemplate`), so every tab page silently rendered as the literal
  `ToString()` of its content object (e.g. "System.Windows.Controls.
  ScrollViewer") instead of the real UI. Fixed by using `HeaderTemplate`
  instead, which is what `ContentSource="Header"` actually looks up.
- No test count change (98 pass); XAML-only, no view-model/logic changes.
  Verified end-to-end by screenshotting the running app: all four tabs
  render as button-styled chips in both the unselected and selected states,
  and every tab's page content (Players grid + detail panel, Tournament
  Settings' create-tournament form, etc.) renders correctly - confirming the
  ContentTemplate/HeaderTemplate regression above was fully fixed, not just
  the header appearance.

## v0.14 — 2026-07-07

- **Entry fees, host cut, and place-based prize payouts.** New generic
  `Tournament.EntryFee`/`HostFeePercentage`/`PrizePlaces` (a new
  `TournamentPrizePlace` entity: `Place` + `Percentage`, one row per paid
  place) apply to Single/Double/Modified Elimination, Round Robin, and Chip
  Tournament. `PrizePool = (EntryFee * entrant count) * (1 - HostFeePercentage)`,
  split across the configured places by percentage (must sum to 100%). Ring
  Game is deliberately excluded - it's a continuous cash game with no discrete
  finishing order, so it keeps its own buy-in/5-ball/9-ball payout fields
  untouched.
- **Chip Tournament's old fixed-dollar buy-in/1st/2nd/3rd payout fields are
  gone**, replaced by the generic system above - its place data (`ChipGameService
  .ComputeStandings`'s `Place`) already mapped cleanly onto it.
  `ChipGameService.StartChipTournament` dropped its `buyIn`/`firstPayout`/
  `secondPayout`/`thirdPayout` params (down to just `startingChips` -
  `tournament.EntryFee` etc. are set by the caller beforehand, same pattern as
  `SeedingRatingSystem`). `ChipGameService.Pot`/`ChipStandingRow.Payout` are
  gone too - callers use the new `PrizePayoutService` instead.
- **New `PrizePayoutService` (Core)** computes placements + payouts for every
  covered format. Round Robin and Chip Tournament already have an exact, never-
  tied placement, reused as-is. Elimination brackets have no placement concept
  beyond the champion/runner-up (the deciding match, found per `BracketKind`:
  the top Winners/Final-side node, or the Grand Final preferring its reset
  match) - 1st/2nd are always exact. 3rd place and below are a **deliberate
  simplification**: remaining entrants are ranked by match win/loss record
  (excluding byes), and entrants with identical records tie, splitting the
  combined payout for the place range they occupy evenly. This is not exact
  bracket-depth traversal (which would need bespoke per-`BracketKind`, per-pod
  graph walking with no existing precedent) - see NOTES.md.
- Migration `AddEntryFeeAndPrizePayouts`: adds `Tournaments.EntryFee`/
  `HostFeePercentage`, new `TournamentPrizePlaces` table, drops
  `ChipGameDetails.BuyInAmount`/`FirstPlacePayout`/`SecondPlacePayout`/
  `ThirdPlacePayout`. Carries over each existing chip tournament's
  `BuyInAmount` into the new `EntryFee` (a clean 1:1 copy) before dropping it;
  the old fixed-dollar payouts have no safe equivalent conversion into
  percentages (can't know if they summed to the full pot), so no
  `TournamentPrizePlaces` rows are synthesized for pre-existing chip
  tournaments - a one-time, low-risk loss since chip payouts shipped the same
  day as this change in the dev DB.
- Tournament Settings' create form: chip-tournament setup shrinks to just
  "Starting chips per player"; a new shared "Entry fee ($) / Total collected
  (live) / Host fee (%) / Number of payout places / Place N: __%" section
  appears for every format except Ring Game, with a live "Total: XX%" hint
  and validation (`CreateTournamentAsync` rejects a non-100% sum, a negative
  fee, or an out-of-range host percentage). The Tournament tab and Display
  window both gained a shared "Prize Payouts" panel (entry fees / host cut /
  prize pool summary + a per-place payout list), populated live for Round
  Robin/Chip Tournament and only once completed for elimination brackets.
- Tests: 98 pass (91 Core + 2 Data + 5 App, up from 89 total) - new
  `PrizePayoutServiceTests` covers the money math, empty-payout edge cases
  (no places configured, Ring Game, an incomplete bracket), exact Round
  Robin/Chip Tournament payouts, exact Single Elimination 1st/2nd with tied
  3rd-4th, exact Double Elimination with no ties at all (every place is
  unambiguous for N=4), and a Modified Single Elimination 8-entrant pod
  producing three separate tied-pair tiers (3rd-4th/5th-6th/7th-8th).
  `ChipGameServiceTests`/`ChipGamePersistenceTests` updated for the trimmed
  `StartChipTournament` signature.
- Verification note: no UI-automation tool was available this session, so the
  create-tournament flow, live total/percentage hints, and the new Prize
  Payouts panel were not click-tested end-to-end. Verified instead: a clean
  build, all 98 tests green, the migration applying successfully against the
  real dev database, and the built exe launching and rendering both windows
  without error. The user opted to ship on this basis and spot-check manually
  afterward rather than block the release on it.

## v0.13 — 2026-07-07

- **Modified Single Elimination**, a new `TournamentFormat` modeled on APA's
  official format (confirmed against APA's own reference diagram and directly
  with the user): entrants are randomly drawn (not rating-seeded) into pods of
  8. Each pod runs Round 1 -> Losers Round 1 (a loss here eliminates outright)
  -> Winners Round 2 -> Losers Round 2 ("receiving": pairs a Losers-Round-1
  survivor with a Winners-Round-2 loser) -> a Final Four, whose 2 winners
  become that pod's "reps." Every pod's reps then feed one ordinary
  single-elimination bracket (semifinal/final for 2 pods, quarterfinal onward
  for 4+) with no further consolation chances - "once it enters the
  semifinal/final it's single elimination." Available to both Players and
  Teams, like Single/Double Elimination; requires an entrant count that's a
  multiple of 8 and a power of 2 (8, 16, 32, 64...) for now.
- `BracketGenerationService.GenerateModifiedSingleElimination` reuses the
  double-elimination "receiving round" helper as-is for each pod's Losers
  Round 2, and reuses the existing round-building recursion (parameterized
  with a new `BracketSide.Final`) for the cross-pod single-elimination stage -
  `RecordMatchResult` needed **zero changes**, since it already only drops a
  loser further when the completed node is on the Winners side with a wired
  `FeedsIntoLoserNodeId`, which is exactly how this format's Losers-Round-1/2
  nodes are (deliberately) left unwired.
- `BracketDetail.IsDoubleElimination` (bool) became a `BracketKind` enum
  (`SingleElimination`/`DoubleElimination`/`ModifiedSingleElimination`),
  explicitly numbered to match the old bool's stored ints - the migration was
  a plain column rename with no data conversion needed.
- Two real bugs found and fixed while building this (see NOTES.md): (1) the
  cross-pod round's winner-propagation silently used the completed node's own
  `PositionInRound` for slot inference, which is ambiguous once nodes come
  from different pods with independent numbering - a 16-entrant playthrough
  test caught the semifinal never materializing, fixed by setting
  `FeedsIntoWinnerSlot` explicitly from the interleaved list's own index. (2)
  `IsEliminationBracket` in both `TournamentViewModel` and
  `DisplayWindowViewModel` still only listed Single/Double Elimination, so the
  new format's bracket silently failed to render in the UI despite generating
  correctly - caught by the manual run-through, not by the (format-agnostic)
  Core tests.
- Tests: 89 pass (82 Core + 2 Data + 5 App, up from 81 total - added
  `ModifiedSingleEliminationBracketTests` covering the invalid-entrant-count
  rejection, the exact 13-match shape/sequence for a standalone 8-entrant pod,
  and a 16-entrant playthrough proving 2 pods each contribute exactly 2 reps
  into a real semifinal/final). Verified end-to-end in the running app:
  created an 8-player Modified Single Elimination tournament, confirmed "Use
  Teams" appears and "Seed by rating" is hidden, confirmed the draw order is
  genuinely random (not alphabetical/rating-based), played through Round 1 and
  watched Winners Round 2 and Losers Round 1 populate correctly with the right
  winners/losers.

## v0.12 — 2026-07-07

- **Teams tab.** New roster CRUD tab, mirroring the Players tab but simpler -
  a `Team` entity is just a name, no player membership tracked. Backed by
  `ITeamRepository`/`TeamRepository` (mirrors `IPlayerRepository`) and a
  `TeamEditorViewModel`/`Teams` collection on `MainWindowViewModel`.
- **Team entrants for Single/Double Elimination.** `TournamentEntrant.PlayerId`
  is now nullable and gained a nullable `TeamId`/`Team` pair, plus a
  `DisplayName` accessor (`Player?.FullName ?? Team?.Name ?? "TBD"`) so every
  display/status-message call site works for either kind of entrant.
  `Tournament.UsesTeams` (new bool) records the choice made at creation.
  `TournamentViewModel` gained a `UseTeams` toggle (only offered when
  `NewTournamentFormat` is Single/Double Elimination - `IsTeamEligibleFormat`)
  that swaps the entrant checklist between `EntrantCandidates` (Players) and
  a new `TeamCandidates`, and hides the meaningless "seed by rating" control
  for team tournaments. The post-creation "Add" picker on the Tournament tab
  does the same swap based on `ActiveTournament.UsesTeams`.
- The bracket engine itself (`BracketGenerationService`, `Match`,
  `BracketNode`) needed **zero changes** - it already worked purely off
  `TournamentEntrant.Id`/`SeedNumber`, never touching `.Player` directly.
  `SeedingService.GetRating` was refactored to take the whole
  `TournamentEntrant` (returns null for a Team entrant, same as an unrated
  Player) and its name tie-break now uses `DisplayName`, so a team tournament
  seeds gracefully by team name with no special-casing.
- Migration `AddTeams`: new `Teams` table, `TournamentEntrants.PlayerId` made
  nullable, new nullable `TournamentEntrants.TeamId` FK, new
  `Tournaments.UsesTeams` column (default false) - additive, no data loss.
- Tests: 81 pass (74 Core + 2 Data + 5 App, up from 79/2/... - added
  `AssignSeeds_TeamEntrantsHaveNoRatingAndSortByName` and
  `HasRating_IsFalseForTeamEntrants` to `SeedingServiceTests`). Verified
  end-to-end in the running app: added 4 teams on the new Teams tab, created a
  Single Elimination tournament with "Use Teams" checked (confirmed the
  Player checklist and "Seed by rating" hid, the Team checklist appeared),
  confirmed the resulting bracket showed the seeded team names (not "TBD"),
  confirmed the Tournament tab's post-creation row showed an "Add Team:"
  picker for that tournament, and confirmed switching format to Round Robin
  hides the "Use Teams" checkbox entirely (auto-unchecking it).

## v0.11 — 2026-07-07

- **Add players after creation.** A new "Add Player" picker on the Tournament
  tab lets the operator add a roster player to the selected tournament as
  long as no match/game has actually been played yet (`CanAddEntrant` in
  `TournamentViewModel`, checked per format: no match started for
  Single/Double Elimination/Round Robin, only buy-ins recorded for Ring Game,
  no games logged for Chip Tournament). For Single/Double Elimination and
  Round Robin, adding a player discards and regenerates the whole
  bracket/schedule from scratch (safe pre-play, since nothing has a result
  yet); double elimination still requires the new total to be a power of 2.
  Regeneration needed a new `ITournamentRepository.TrackRemoved` (mirrors
  `TrackNew`) to discard the old `BracketDetail`/`BracketNode`/`Match` rows.
- **Required table count.** Tournament Settings has a new "Number of tables"
  field, required and validated for every format except Ring Game; creating
  the tournament bulk-creates that many `Table` rows. Existing tournaments
  with zero tables (created before this version) simply can't start a match
  until a table is added via the existing "Add Table" button.
- **Match Start/Finish replaces Report.** `MatchStatus` gained an `InProgress`
  value (explicit enum values so existing persisted `Completed` rows don't
  shift). A match now goes `Scheduled` -[Start]-> `InProgress` -[Finish]->
  `Completed`. Starting requires a table to be assigned and blocks if that
  table already has another in-progress match on it. Finishing is what now
  finalizes the score/winner and advances the bracket (`RecordMatchResult`
  rejects finishing a match that was never started).
- **Per-match timer.** `Match.StartedAtUtc`/`FinishedAtUtc` (new nullable
  columns) drive a live "mm:ss" elapsed display while a match is in progress
  (ticked once a second by a `DispatcherTimer` in `TournamentStateService`)
  and a frozen "Finished in ..." readout once complete.
- **Two real bugs found and fixed while building this** (see NOTES.md for
  detail): (1) `TournamentRepository.TrackRemoved` used `DbContext.Remove()`,
  which cascades through the whole reachable navigation graph and threw a
  duplicate-tracked-entity exception given `GetByIdAsync`'s multiple Include
  paths onto the same Match/Player rows - fixed by using
  `Entry(entity).State = EntityState.Deleted` instead, which only marks the
  one entity. (2) `PoolTournamentDbContext`/`ITournamentRepository`/
  `IPlayerRepository` were registered `Scoped`, but the singleton
  `TournamentStateService` and transient `TournamentViewModel` each captured
  a *different* Scoped instance (a DI "captive dependency"), so any match
  mutation made through `State.ActiveTournament` silently failed to persist
  once saved through the ViewModel's own repository - fixed by registering
  all three as `Singleton`, matching how the app already behaves (one
  `_appScope` for its entire lifetime).
- Migration: `AddMatchTimingAndInProgressStatus` (adds `Matches.StartedAtUtc`,
  `Matches.FinishedAtUtc`; additive, no data loss).
- Tests: 79 pass (72 Core + 2 Data + 5 App, up from 77/2/4 - added
  `RecordMatchResult_ThrowsIfMatchNotStarted` and
  `TournamentEntrantAdditionTests.AddEntrant_ToSingleElimination_...`, the
  latter written against the real `TournamentViewModel`/`TournamentStateService`
  wired together, which is what actually caught the DI bug above). Verified
  end-to-end in the running app: created a Single Elimination tournament with
  a table count, confirmed the field hides for Ring Game; added a 5th player
  pre-play and watched the bracket regenerate with correct names/seeds;
  confirmed Start is blocked with no table and blocked on a table already in
  use; watched the live timer tick during an in-progress match; finished
  matches and confirmed the score, winner, bracket advancement, and "Finished
  in ..." duration all survive a full app restart (this is what surfaced and
  proved the fix for the DI bug - the original code showed the same result on
  screen either way, only a real restart revealed nothing had actually saved).

## v0.10.1 — 2026-07-07

- Reorganized the tournament UI. Renamed the "Settings" tab to "Tournament
  Settings" and moved the entire create-tournament form there - the game type
  (8/9/10-ball) picker, the format (single/double-elim, round robin, ring,
  chip) picker, seed-by-rating, the format-specific ring/chip setup fields, the
  entrant checklist + Refresh, and the Create button. The Tournament tab's left
  column now holds only the tournament picker list (fills the column) plus a
  hint that creation lives on Tournament Settings; the right side is unchanged
  (tables, bracket tree, standings, ring/chip operator controls). The moved
  form binds to the same shared TournamentViewModel (its tab content sets
  DataContext="{Binding Tournament}"), so a tournament created on Tournament
  Settings shows up in the Tournament tab's picker. The app Appearance note now
  sits below the create form on Tournament Settings. XAML-only relocation - no
  view-model or logic changes; the create command and all bindings are the
  byte-identical, already-verified ones from before the move. Tests unchanged
  (77 pass). Verified end-to-end in the running app: the Tournament Settings
  tab renders the full form with Game/Format/Seed combos populated from the VM
  enums and the entrant list loaded (proving the relocated DataContext resolves
  every binding), entrant checkboxes toggle, and the Tournament tab shows the
  picker (listing existing tournaments) with the hint and the tables/operator
  area.

## v0.10 — 2026-07-07

- Removed all in-app color schemes. Previously the Settings tab let the user
  pick one of four color schemes (Green/Red/Blue/Grey), each with its own
  light/dark palette, persisted to settings.json. Now the app has a single
  neutral palette (Windows 11-style greys + the standard system accent blue)
  and only inherits the Windows "choose your color mode" light/dark setting,
  tracked live. Deleted the 8 `Palette.{Scheme}.{Light,Dark}.xaml` files, the
  `AppColorScheme` enum, and the `AppSettingsStore` (nothing to persist now);
  added `Palette.Light.xaml` / `Palette.Dark.xaml`. `ThemeService` no longer
  has a color-scheme axis - it just swaps the light/dark palette on the Windows
  setting. The dark-mode native title bar now uses the neutral chrome color
  instead of a scheme accent. Settings tab's swatch buttons replaced by an
  "Appearance" note. Tests: unchanged (77 pass). Verified end-to-end: launched
  the app in dark mode (neutral graphite + blue accent, dark title bar), toggled
  Windows to light mode live and confirmed the app repainted instantly to the
  neutral light palette (white surfaces, light title bar), and confirmed the
  Settings tab shows the new note with no swatches.

## v0.9.1 — 2026-07-07

- Scrollbars on every main tab so content is never clipped off-screen at
  smaller window sizes (previously the create-tournament form's lower fields
  and Create button, the player editor's lower fields, and off-screen table
  buttons could all be unreachable on a short/narrow window). Wrapped the
  Players editor column and the Tournament left create-form panel in vertical
  ScrollViewers, the tables row in a horizontal ScrollViewer, and the Settings
  pane in a ScrollViewer; the players grid, standings/ledger grids, and the
  bracket tree already scrolled on their own. XAML-only, no behavior change.
- Verified by rendering all three tabs (Players, Tournament, Settings) at a
  cramped 900x520 window and confirming the scrollbars appear and every
  control (Create Tournament button, Save button, off-screen table buttons)
  is reachable. Tests unchanged at 77.

## v0.9 — 2026-07-07

- Chip tournament, the last unimplemented format. Confirmed the ruleset with
  the user: a "lives" chip game (loser drops a chip, winner unchanged; out at
  0; last player holding a chip wins), games logged ad-hoc between any two
  active players (no fixed rounds/pairings), with a dollar buy-in funding a
  pot and configurable 1st/2nd/3rd payouts.
- `ChipGameService` (pure/testable): `StartChipTournament` (gives everyone the
  same starting chips, records buy-in/payout settings, marks InProgress),
  `RecordGame` (validates both players are active and distinct, drops the
  loser a chip, eliminates at 0, completes at one player left),
  `ComputeStandings` (replays the game log to chip counts + finishing places -
  first out finishes last, champion is 1st - orders active-by-chips then
  eliminated-by-reverse-elimination, maps places to payouts), and `Pot`
  (buy-in times entrant count). Nothing about chips/places is stored - always
  recomputed from the log.
- New entities `ChipGameDetail` (1:1 with Tournament, like BracketDetail /
  RingGameDetail - starting chips, buy-in, 1st/2nd/3rd payouts) and
  `ChipGameEntry` (a winner/loser/sequence game-log row). Reused
  `TournamentEntrant.IsEliminated` as "out of chips". EF migration
  `AddChipTournament` (two new tables, no changes to existing ones).
- Tournament creation now offers Chip Tournament (starting-chips, buy-in, and
  1st/2nd/3rd payout fields, shown only for that format). The admin Tournament
  tab gains a chip panel - a one-line "N of M left · C chips each · Pot $X"
  status, a Winner/Loser picker + "Record Game" over the still-active players,
  and a live standings grid (place, player, chips, payout). The read-only
  Display window mirrors the standings as a card board (leader highlighted,
  eliminated players dimmed with their finishing place). The
  "chip tournaments aren't supported yet" guard is gone.
- 7 new `Core.Tests` (71 total): start validation, loser-drops-a-chip /
  winner-unchanged, elimination at 0 and completion with champion first,
  reject same-player / eliminated-player games, first-out-finishes-last with
  payouts following place, and eliminated places locking while others play.
- 1 new `Data.Tests` integration test against real SQLite (2 total): the full
  create -> reload -> record-game (persisted via `TrackNew`) -> reload ->
  eliminate -> complete flow, asserting chip counts, eliminations, places, and
  the game log all survive each reload.
- Verified end-to-end by seeding a real 6-player chip tournament through the
  actual services and rendering the real `MainWindow` (operator panel) and
  `DisplayWindow` (standings board) to PNG - the status line, record-game
  pickers, standings grid, locked eliminated places, and dimmed-card display
  all render correctly. Persistence (the risky already-tracked-aggregate
  `TrackNew` insert) is covered by the integration test above.

## v0.8.1 — 2026-07-06

- Seed numbers now render on every match box (both windows): a small muted
  seed before each player name, matching digitalpool's seeded-bracket look.
  Added `Player1Seed`/`Player2Seed` to `MatchRowViewModel` (from the
  entrant's `SeedNumber`; null for BYE/TBD) and threaded seed through
  `PlayerLineViewModel`.
- Carried the bracket tree to the operator's Tournament tab. It previously
  showed the editable bracket as flat round columns; it now uses the same
  tree layout as the Display window, with editable boxes - each box keeps
  the inline score TextBoxes, and the live (reportable) match shows a footer
  with the table picker + Report button (hidden on finished/pending boxes,
  which centre their two lines). Round robin keeps the simple round-column
  list, now using the same editable card. Reporting wiring
  (ReportResultCommand, score/table bindings) is unchanged from the
  previously-verified flat card - only its position moved.
- Refactored the read-only bracket templates (player line, match card, box,
  connector, header, section label, canvas placement) into a shared
  `Themes/BracketTemplates.xaml` merged in App.xaml, so both windows render
  from one source; the operator tab adds only its editable card/box on top.
  `BracketLayoutBuilder.Build` now takes box width/height/row-gap so the
  compact display and the taller editable operator boxes share one
  algorithm.
- No test count change (68 total: 64 Core + 4 App); the builder's tests
  still pass with the parameterised signature. Verified by rendering the
  real `DisplayWindow` and the real `MainWindow` (Tournament tab) to PNG for
  seeded single- and double-elimination brackets - seeds, winner highlights,
  the editable Report footer on the live match, and the winners/losers
  banding all render correctly. Dev DB restored to empty afterward.

## v0.8 — 2026-07-06

- Redesigned the read-only Display window's bracket into a real bracket tree,
  using digitalpool.com's bracket as the visual blueprint. Previously both
  windows showed each round as a flat vertical stack of cards in a column,
  with no tree structure. The Display window now lays matches out as a
  classic elimination bracket: round columns marching left-to-right, each
  match positioned at the vertical midpoint of the two feeder matches that
  flow into it, three-segment elbow connectors joining them, and the winner's
  line in each finished match highlighted (accent fill, dark bold text, its
  score cell knocked out to let the accent show).
- Double elimination stacks a "Winners Bracket" band above a "Losers Bracket"
  band (each its own left-to-right tree with a section label and per-column
  round headers), with grand-final match(es) in a trailing column aligned to
  the winners final and both finals feeding in. Round robin keeps the simple
  round-column list (now using the same match-card look); ring game is
  unchanged.
- New `BracketLayoutBuilder` (pure, in App) computes the pixel layout - box
  positions, connector segments, headers, section labels, total extent -
  purely from each round's (Side, RoundNumber, ordered matches), using the
  standard pairing rules (a round with twice the next round's matches feeds
  pairwise; an equal-count losers "receiving" round feeds straight across) so
  no bracket-node graph is needed. Rendered on a Canvas via four overlaid
  layers (connectors, section labels, headers, boxes). `RoundGroupViewModel`
  now carries the `BracketSide`; `MatchRowViewModel` exposes `Player1Line`/
  `Player2Line` projections so the winner highlight is a DataTrigger on named
  template parts (avoids the local-value-beats-trigger trap in NOTES.md).
- 4 new `App.Tests` (the first tests in that project): empty input, single-
  elimination column/box counts and even column spacing, each match centred
  between its feeders with the right connector count, and double-elimination
  winners-above-losers banding with section labels. Core.Tests unchanged at
  64; total 68.
- Verified end-to-end by seeding a real 8-player single- and double-
  elimination tournament through the actual services into a scratch copy of
  the app's database, then rendering the real `DisplayWindow` (real XAML +
  Green/Dark palette) to PNG via a small harness - confirmed the tree shape,
  winner highlights, pending-match boxes, connectors, and the winners/losers
  banding all render correctly. (Went the render-to-PNG route rather than
  driving the live UI because UI Automation can't see this app's tab content
  and synthetic clicks are unreliable here - see NOTES.md. The user's dev DB
  was empty before and was restored to empty afterward.)

## v0.7 — 2026-07-06

- Ring game, the first non-bracket format and the first to track money.
  Clarified with the user that this is a rotation-order ring game (9-ball):
  N players pay an entry fee and shoot in a fixed drawn order for the
  session; pocketing the 5 pays out and play continues, pocketing the 9
  pays out and ends the rack (the break rotates to the next player).
- `RingGameService` (pure/testable): `StartRingGame` (charges buy-ins,
  draws rotation into `TournamentEntrant.SeedNumber`, seats the opening
  breaker), `RecordMoneyBall` (5 vs 9 semantics), `AdvanceShooter`
  (miss/turn passes, skipping cashed-out players and wrapping), `CashOut`
  (marks `IsEliminated`, stamps realized net, completes the tournament at
  one player left), and `ComputeStandings`/`PotRemaining`. Money is
  conserved: every player's net sums to the negative of the pot still on
  the table. Nothing about net/pot is persisted - always recomputed from
  the ledger.
- New entities `RingGameDetail` (1:1 with Tournament, like BracketDetail -
  buy-in, 5/9 payouts, current rack, current shooter) and `RingLedgerEntry`
  (BuyIn/MoneyBall/CashOut rows). Reused `TournamentEntrant.SeedNumber` as
  the drawn rotation position and `IsEliminated` as "cashed out" to keep
  the entrant schema unchanged. EF migration `AddRingGame` (two new tables,
  no changes to existing ones).
- Tournament creation now offers Ring Game (buy-in and 5/9 payout fields,
  shown only for that format; no entrant-count restriction). Chip
  tournament remains the only unsupported format. The admin Tournament tab
  gains a live ring panel - rotation cards with the current shooter
  highlighted and cashed-out players dimmed, "Made the 5 / Made the 9 /
  Miss" and per-player "Cash Out" controls, a one-line "Rack N · Pot $X ·
  Up: [player]" status, and a money ledger grid. The read-only Display
  window mirrors the rotation + money board off the same shared state.
- 11 new `Core.Tests` (64 total): buy-in/rotation/first-shooter setup,
  <2-player rejection, 5-ball (pay + keep table) vs 9-ball (pay + rack
  advance + break rotation), shooter advancement with wrap, rotation
  skipping a cashed-out player, cash-out-while-your-turn handoff, realized
  net on cash-out, completion at one player left, rejecting a cashed-out
  shooter, and net-ordering + money-conservation of standings.
- 1 new `Data.Tests` integration test against real SQLite: the full
  create -> reload -> made-the-9 (persisted via `TrackNew`) -> reload ->
  cash-out -> reload flow, asserting rotation, rack, shooter, winnings,
  net, pot, and elimination all survive each reload.
- Verified: the built exe launches cleanly against a real database (the
  `AddRingGame` migration applies on startup, MainWindow XAML incl. the new
  ring panel parses, DI resolves, no error log). The ring-game logic and
  its full persistence round-trip were verified via the integration test
  above rather than synthetic UI clicks, since UI Automation can't see this
  app's tab-page content and synthetic clicks are unreliable here (both
  documented in NOTES.md); the app was confirmed to start and render.
- Environment note (see NOTES.md): the .NET SDK had gone missing on this
  machine (only the runtime remained), blocking all builds; reinstalled the
  .NET 8 SDK via winget to proceed.

## v0.6.2 — 2026-07-06 (UI)

- Removed `Player.IsActive` and the whole Deactivate workflow (the
  "Active" roster grid column, the "Active" checkbox and "Deactivate"
  button on the detail panel, and the `DeactivatePlayerCommand`) - not
  needed, by explicit request. Entrant candidates for a new tournament
  are no longer filtered by this flag; every player is eligible.
  `RemovePlayerIsActive` migration drops the column - verified against
  the real dev database, including a player that had actually been
  deactivated in an earlier session, which now loads and appears as a
  normal, selectable entrant candidate again.
- `Table.IsActive` (a different entity, an unrelated feature) was left
  untouched - the migration only targets the `Players` table.
- Verified manually: ran the app against the existing dev database,
  confirmed the roster grid and detail panel no longer show any
  Active/Deactivate UI, and confirmed a previously-deactivated player now
  shows up normally in both the roster and the Tournament tab's entrant
  checklist.

## v0.6.1 — 2026-07-06 (UI)

- Removed `Player.UsaplRating` (and `RatingSystem.Usapl`) - flagged as a
  duplicate of Fargo Rate, so kept only one. Removed the "USAPL" roster
  grid column and "USAPL Rating" detail-panel field; "Seed by rating" no
  longer offers USAPL as a choice. `RemoveUsaplRating` migration drops the
  column - verified against the real dev database (8 existing players
  loaded cleanly with no errors after the migration ran).
- Relabeled "Fargo Rate" to "Fargo Rating" everywhere it's user-facing
  (detail panel and the validator's negative-rating error message); the
  underlying `Player.FargoRate` property/column name is unchanged.
- Verified manually: ran the app against the existing dev database,
  confirmed the roster grid and detail panel no longer show USAPL, the
  Fargo field now reads "Fargo Rating", and all 8 pre-existing players
  still loaded correctly.

## v0.6 — 2026-07-06

- `RoundRobinSchedulingService.GenerateSchedule`: circle-method scheduler -
  fixes one entrant, rotates the rest each round, padding with a ghost bye
  slot for odd entrant counts (no Match is created for whoever draws the
  bye that round). Produces N rounds for odd N and N-1 for even N, with
  every entrant playing every other entrant exactly once. `Match` gained a
  `RoundNumber` column (`AddRoundRobinRoundNumber` migration) since round
  robin has no bracket/`BracketNode` to hang a round number off of.
- `RoundRobinStandingsService.ComputeStandings`: ranks entrants by wins
  descending; entrants still tied on wins are ordered by head-to-head
  record within just that tied group, then (still tied) by point
  differential, then (still tied) by games-won % - each rule only breaks
  ties the previous rule couldn't. Computed on demand from completed
  `Match` rows every time, never persisted separately.
- Tournament creation now supports Round Robin as a format choice (no
  entrant-count restriction, unlike double elimination's power-of-2
  requirement). Reporting a result now also completes the tournament and
  announces a champion (the #1 standings row) once every round-robin match
  is done, alongside the existing bracket-final-match completion path.
- New "Standings" panel next to the bracket/round view, visible only for
  round-robin tournaments (rank/wins/losses/diff/games % columns), live-
  updating on every reported result.
- 16 new `Core.Tests` (53 total): schedule round-count and every-pair-once
  checks for both odd and even entrant counts, no-repeat-within-a-round
  check, and standings tests for the wins-ranking, incomplete-match
  exclusion, head-to-head-before-point-differential, and point-
  differential-fallback-on-a-head-to-head-cycle cases.
- Verified manually end-to-end: created a 4-entrant round robin, confirmed
  the 3-round schedule (each player appearing exactly once per round),
  reported all 6 results through the UI, watched the Standings panel
  update live after each one (including a real point-differential-over-
  games-% tiebreak resolving live between two 2-0 entrants), and confirmed
  the tournament completed with the correct champion announced.
- Bug caught during that verification (see NOTES.md): the in-app "Report
  Result" button's *first* click after typing scores routinely did nothing
  (no error, no state change) - a second click always then worked. Root
  cause not identified; documented as a UI quirk to watch for, not
  fixed, since retrying resolves it and no data corruption was observed.
  A separate false alarm during the same session (an apparent FOREIGN KEY
  crash) turned out to be caused by clicking that same button twice in
  quick succession while automating the UI, not a real defect - confirmed
  by replaying the exact same sequence twice against copies of the real
  database with no failure.

## v0.5 — 2026-07-06

- Three new color schemes (Red, Blue, Grey) alongside the existing Green,
  each with its own light+dark palette pair following the same
  structure/shading as Green's (deep near-black background, a vivid
  mid-bright accent, muted borders, pale text) with the hue rotated -
  `Themes/Palette.{Scheme}.{Light,Dark}.xaml`, 6 new files.
- New "Settings" tab: four color swatches: click one to switch schemes
  live, no restart needed. The active scheme gets a highlighted border.
- `ThemeService.ColorScheme` (new, an `AppColorScheme` enum) is now a
  second axis alongside the existing Windows light/dark tracking - the
  active palette dictionary is `Themes/Palette.{ColorScheme}.{Light,Dark}`,
  computed from both. Persisted to
  `%LOCALAPPDATA%\PoolTournamentManager\settings.json` (new
  `AppSettingsStore`) and reloaded on startup.
- Verified manually: all 4 schemes render correctly in both light and dark
  mode (including the title bar), switching one live repaints every open
  window instantly, and the choice survives an app restart.
- Bug caught during that verification (see NOTES.md): `System.Text.Json`
  serializes enums as bare integers by default, silently failing (and
  falling back to Green) against a hand-written string value in the
  settings file - fixed by adding `JsonStringEnumConverter` so the
  persisted file is actually human-readable/editable as intended.

## v0.4.2 — 2026-07-06 (UI)

- Fixed button text silently rendering in `TextPrimaryBrush` instead of the
  intended `AccentPrimaryTextBrush` (white in light mode) - see NOTES.md.
  Buttons now get an explicit `ContentTemplate` so their text color is a
  real local value instead of losing to the global implicit `TextBlock`
  style.
- Dark mode's window chrome - the native title bar (via new
  `TitleBarColorizer`, DWM `DWMWA_CAPTION_COLOR`/`DWMWA_TEXT_COLOR`), the
  header banner behind the logo, and the tab strip - now matches the button
  green (`WindowChromeBrush`, a new palette key), while `AppBackgroundBrush`
  still governs the actual content area (grids, cards, bracket view) with
  the original deep-green palette. Went through a couple of overshoots
  first (matching the *entire* app background to the button green, which
  made buttons disappear into it) before landing here by explicit
  iteration with the user.
- The selected tab now reads as "cut into" the content area below it
  (its background switches to `AppBackgroundBrush`) rather than using a
  colored underline, since the underline's obvious color choice
  (`AccentPrimaryBrush`) is now the same as the strip it'd sit on.
- `ThemeService` now also re-colors every open window's title bar on every
  theme change (live, no restart), and exposes `ApplyTitleBar` for a
  newly-opened window (e.g. the Display window) to call once on
  `SourceInitialized`.

- Fixed button text silently rendering in `TextPrimaryBrush` instead of the
  intended `AccentPrimaryTextBrush` (white in light mode) - see NOTES.md.
  Buttons now get an explicit `ContentTemplate` so their text color is a
  real local value instead of losing to the global implicit `TextBlock`
  style.
- Dark theme's `AppBackgroundBrush` changed to the same green as
  `AccentPrimaryBrush` (#8FCB3E), by explicit request - confirmed with the
  user that this means buttons/borders blend into the background, visible
  mainly via their white text.

## v0.4.1 — 2026-07-06 (UI)

- Color scheme derived from `images/SwampThingFill_square_11720.png` (deep
  swamp greens, chartreuse highlights) and `images/You Chalkin To Me.png`
  (the gator's teal polo shirt) - sampled to exact hex values rather than
  eyeballed. Two palettes (`Themes/Palette.Light.xaml` /
  `Palette.Dark.xaml`), same brush keys in both, each themed independently
  for contrast (e.g. the chartreuse accent becomes a deeper forest green on
  a light background).
- `ThemeService`: reads the Windows "choose your color mode" setting
  (`HKCU...Themes\Personalize\AppsUseLightTheme`) at startup and live-tracks
  it via `SystemEvents.UserPreferenceChanged`, swapping the active palette
  dictionary with no app restart needed - verified by flipping the Windows
  setting while the app was running and watching it repaint immediately.
- `Themes/Generic.xaml`: shared themed styles for every control type used
  by the app. Button, TabItem, and ComboBox needed full `ControlTemplate`
  overrides, not just Setters - their default chrome ignores `Background`
  entirely (see NOTES.md).
- App icon (`Assets/AppIcon.ico`, multi-resolution, transparent background)
  and header logo (`Assets/Logo.png`, transparency-keyed) generated from
  "You Chalkin To Me.png" - shows in the taskbar, title bar, and both
  windows' headers.
- Verified manually: light and dark rendering of both windows, a live
  Windows-setting toggle in each direction, taskbar/title-bar icon
  rendering, and that the re-templated ComboBox still opens and selects
  correctly (not just looks right).

## v0.4 — 2026-07-06

- `BracketGenerationService.GenerateDoubleElimination`: builds a losers
  bracket alongside the winners bracket, wiring each winners-bracket round's
  losers into the correct losers-bracket round (a "receiving" round once
  counts already match, preceded by a pure "consolidation" round whenever
  they don't) and a Grand Final between both brackets' champions, with a
  single bracket-reset rematch if the losers-bracket champion wins it.
  Requires an exact power-of-2 entrant count for now (2/4/8/16/32...) -
  seeding byes through both brackets at once is a known gap, called out in
  the UI's validation message rather than silently mishandled.
- `RecordMatchResult` now returns every newly-materialized match a single
  reported result can produce (up to two: the winner's advance and the
  loser's drop into the losers bracket), not just one.
- `BracketNode` gained explicit `FeedsIntoWinnerSlot`/`FeedsIntoLoserSlot`
  fields (see NOTES.md) so losers-bracket "receiving" rounds - which mix a
  losers-bracket survivor with a freshly-dropped winners-bracket loser on the
  same node - can't collide on which slot each side lands in.
  EF migration `AddDoubleEliminationSlots`.
- Tournament creation now supports Double Elimination as a format choice,
  validating the power-of-2 entrant count with a clear message when it isn't.
- Bracket display (both the admin Tournament tab and the read-only Display
  window) groups rounds by bracket side, not just round number, and labels
  them "WB Round N"/"WB Final", "LB Round N"/"LB Final", "Grand Final", and
  "Bracket Reset" - single-elimination brackets keep their original
  unprefixed titles.
- 8 new `Core.Tests` (37 total): non-power-of-2 rejection, node-shape checks,
  a full 4-entrant playthrough with no reset, a full 4-entrant playthrough
  that forces a bracket reset, and a full 8-entrant playthrough that
  exercises the losers-bracket consolidation rounds.
- Verified manually end-to-end: created a 4-entrant double-elimination
  tournament, played it so the losers-bracket champion beat the winners-
  bracket champion in the Grand Final (forcing a reset), played the reset,
  and confirmed the champion and "Completed" status in both windows.

## v0.3 — 2026-07-06

- `TournamentStateService` (DI singleton): the single shared source of truth
  for the currently-open tournament, its bracket rounds, and its tables -
  injected into both the admin window's `TournamentViewModel` and the new
  `DisplayWindowViewModel`, so both windows are bound to the exact same
  objects with no messaging/polling needed to stay in sync.
- `DisplayWindow`: new read-only second window (dark/projector-style theme)
  showing the tournament name/status, a live "Now Playing" table board, and
  the full bracket with completed matches' winners highlighted in gold.
  Structurally read-only - its ViewModel exposes no `ICommand` mutators, only
  projections over the shared state.
- "Open Display Window" button on the admin window's Tournament tab, opens/
  activates a single display window instance via DI (`IServiceProvider`).
- Verified manually end-to-end: created a tournament, opened the display
  window, assigned a table and reported the final score entirely from the
  admin window, and confirmed the display window reflected each change
  immediately (status, "Now Playing" table board, gold winner highlight)
  without any restart or manual refresh.
- Two real bugs found and fixed during that verification (see NOTES.md):
  the winner-highlight and "table open" fallback text never appeared because
  local property values on the same XAML elements were silently overriding
  the Style triggers meant to change them.

## v0.2 — 2026-07-06

- `Tournament`, `TournamentEntrant`, `Table`, `Match`, `BracketDetail`,
  `BracketNode` entities + `GameType`/`TournamentFormat`/`TournamentStatus`/
  `RatingSystem`/`BracketSide`/`MatchStatus` enums.
- `SeedingService`: orders entrants by a chosen rating system (Fargo/USAPL/
  TAP/APA 8-ball/APA 9-ball), missing ratings sort last.
- `BracketGenerationService`: standard recursive seed-pairing single-elim
  generation (byes to top seeds for non-power-of-2 entrant counts) and
  score-entry-driven advancement, materializing each round's matches only
  once both slots are known. 29 passing `Core.Tests`, including bye counts
  for N = 3, 5, 6, 7, 11 and a full 6-entrant bracket played to completion.
- EF Core migration `AddTournamentBracket`; `ITournamentRepository` with a
  `GetByIdAsync` that eager-loads the whole tournament/bracket/match graph.
- WPF "Tournament" tab: create tournament + pick entrants from active
  players, live bracket view grouped by round, inline score entry, table
  add/assign, champion banner on completion.
- Verified manually end-to-end via UI Automation: seeded and played a real
  6-entrant bracket (byes to top 2 seeds, correct 4v5/3v6 first-round
  pairing, correct semifinal/final pairings) to a declared champion, and a
  2-entrant tournament to confirm the summary list's status updates live.
- Two real bugs found and fixed during that verification (see NOTES.md):
  round-2+ slots being mis-treated as byes, and new entities attached to an
  already-tracked aggregate failing to persist (`FOREIGN KEY constraint
  failed` for the FK case, silent no-op for the non-FK case).

## v0.1 — 2026-07-06

- Solution scaffolded into `Core` (domain/algorithms, no WPF/DB deps),
  `Data` (EF Core + SQLite persistence), `App` (WPF, MVVM via
  CommunityToolkit.Mvvm), and matching `tests/` projects.
- `Player` entity with contact info + Fargo/USAPL/TAP/APA (8-ball & 9-ball)
  rating fields; `PlayerValidator` enforces required name fields and APA
  skill range 1-9; 12 passing unit tests in `Core.Tests`.
- SQLite persistence via EF Core, database created at
  `%LOCALAPPDATA%\PoolTournamentManager\tournaments.db` on first run,
  `InitialCreate` migration in place.
- WPF admin window: roster grid + detail panel supporting add/edit/save/
  deactivate, wired through DI (`App.xaml.cs`) with a global exception
  handler per CLAUDE.md's best practices.
- Verified manually by running the built exe and driving it via UI
  Automation: added players, confirmed persistence survives a full app
  restart, deactivated a player and confirmed the UI reflects it live.

<!--
Entry format:

## v0.X[.Y] — YYYY-MM-DD

- What changed.
- Why (if not obvious).
-->
