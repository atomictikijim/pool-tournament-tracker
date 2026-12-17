# Pool Tournament Manager — User Guide

This is a step-by-step guide to running a tournament with Pool Tournament Manager,
covering every tab, button, and format the app supports.

## Contents

1. [Getting started](#1-getting-started)
2. [Managing players (Players tab)](#2-managing-players-players-tab)
3. [Managing teams (Teams tab)](#3-managing-teams-teams-tab)
4. [Creating a tournament (Tournament Settings tab)](#4-creating-a-tournament-tournament-settings-tab)
5. [Running a tournament (Tournament tab)](#5-running-a-tournament-tournament-tab)
6. [Entry fees and prize payouts](#6-entry-fees-and-prize-payouts)
7. [The tournament formats explained](#7-the-tournament-formats-explained)
8. [The Display window](#8-the-display-window)
9. [Appearance](#9-appearance)
10. [Your data, backups and restoring](#10-your-data-backups-and-restoring)

---

## 1. Getting started

Launch the app (double-click the exe, or run it from the project as described in
[README.md](README.md)). It opens to the **Players** tab. All of your data — players,
teams, and tournaments — is saved automatically to a local file on your computer;
there is nothing to save manually and nothing to configure before you start.

The app has four tabs across the top:

- **Players** — your roster of individual players.
- **Teams** — your roster of teams (for team-based tournaments).
- **Tournament** — where you run a tournament once it's created: assign tables,
  start/finish matches, watch the bracket or standings.
- **Tournament Settings** — where you create a new tournament and configure it.

### Built-in help

Every tab has a small round **?** button in its top-right corner. Click it to open a
pop-up window with contextual help for that tab — the same walkthroughs covered in this
guide, available right inside the app. The help window is read-only; close it (Close, the
window's X, or the Esc key) to return to what you were doing.

### About

The **About** button in the top-right of the app header (shown on every tab) opens a
pop-up with the app's version, a short description, copyright and license information, and
a link to the project page.

### Data check

**Backups → Check data…** looks through every tournament in the database for the
three things that can be wrong after an old table or bracket problem:

- a table picked or in use by two unfinished matches;
- a finished match whose feeder match never finished - its entrants were not decided
  when it was played;
- a tournament status that does not match its matches (for example, Completed while
  a match is still open).

Each problem is listed with the tournament, what is wrong and the repair. **Repair
all** applies them after a confirmation:

- a table pick is released from the later match - the match already on the table
  keeps it;
- the impossible result is reopened, so it waits for a result it can have - the
  score and times stay, and the table history marks it as a dispute;
- the status is moved **forward** to match the matches: In Progress once a match is
  finished or running, Completed when every match in the bracket is in. A status that
  is ahead of its matches (for example Completed with a match still open) is never
  moved back, so a repair cannot undo a status you chose. Finished matches without
  times still count, and a match left out of the bracket is not read.

Nothing else is touched: names, scores, entrants and prizes stay as they are. A
locked tournament is not checked - unlock it first if you want it checked. Ring Game
and Chip Tournament status is left to their own game state. The check is read-only
until you confirm a repair.

**Repair all** also copies the whole database into the backups folder before it changes
anything, and the window shows the file with its full path. If the copy cannot be saved,
no repair runs. The copy is an ordinary backup in the folder, so a repair you did not
want is undone with **Backups → Restore selected…** - the data from before the repair,
without losing the play since the app started. The twelve-copy clean-up does not take
this one: the repair copy stays until you close the app, so a long session cannot delete
it before you notice the mistake.

### Update check

Each time the app starts, it asks the project's GitHub page for the newest **published
release**. If that release is newer than the version you are running, a button appears in
the header: **Update vX available**. Click it to open the release page in your browser,
where the installer and the release notes are. The app does not download or install
anything itself.

If you are offline, the check is slow or blocked, or no release has been published yet,
nothing appears and nothing is reported as an error - the app opens normally. A
pre-release never offers itself as an update. The version in the About window is the
version you are actually running, and it is what the check compares.

## 2. Managing players (Players tab)

The grid lists every player you've added. Above it is a toolbar with **New
Player**, **Edit**, and **Delete**. Creating and editing both happen in a small
pop-up (modal) window, so the grid always shows your saved roster.

To add a new player:

1. Click **New Player**. A **New Player** window opens.
2. Fill in **First Name** and **Last Name** (required). Email and Phone are optional.
3. Optionally fill in one or more ratings — **Fargo Rating**, **TAP Rating**,
   **APA 8-Ball Skill** (1–9), **APA 9-Ball Skill** (1–9). These are only used if you
   choose to seed a tournament by rating (see [Section 4](#4-creating-a-tournament-tournament-settings-tab)) — leave any you don't
   track blank.
4. Click **Save**. If anything required is missing (or a rating is out of range),
   the window stays open and shows the problem in red so you can fix it. Click
   **Cancel** (or the window's close button) to discard the changes instead.

To edit an existing player, select their row and click **Edit** — or just
double-click the row. The same window opens pre-filled; change any field and
**Save**.

To delete players, select one or more rows (hold **Ctrl** to pick several, or
**Shift** to select a range) and click **Delete**. You'll always be asked to
confirm first, since deletion can't be undone. A player who is currently entered
in a tournament can't be deleted — the status line at the bottom names anyone
that was skipped for that reason.

If the same person is in the list twice, join the two rows instead of deleting
one:

1. Select the row that should go, then click **Merge…** (it is already offered as
   the row to merge away).
2. Pick the **row to keep** and read the summary under the boxes.
3. Click **Merge**.

Every tournament entry of the removed row moves to the kept row, so the season
history, the standings and the head-to-head lines are joined on one player.
Scores, tables and results do not change. A blank Fargo, TAP or APA rating on the
kept row is filled from the removed row; a rating the kept row already has stays
as it is. The removed row is then deleted. If one event already holds both rows,
that event keeps both and the status line names it — one event cannot have one
person in against themselves.

### Season history

Select a player and the panel beside the grid shows what they have done across
all your events, archived ones included:

- **Record and place** — how many matches they won and lost, the win rate, and
their place in the season standings by matches won. The line under it says how
many of the events they entered they actually played in. An event counts as
played in once the player has a match on a table there, so a roster spot for next
week is not counted as attendance. A bye does not count as a match; a forfeit
counts as the win or loss the bracket gave it.
- **Season standings** — every player who has played at least one match, ordered
by matches won, then win rate, then name. A player with no completed match yet is
not ranked.
- **Head to head** — each opponent the player has met, with how many matches each
of them won, across every event.

The panel re-reads when you select a player and when you return to the Players
tab, so a result finished on the Tournament tab shows up without a restart.
Nothing on the panel changes a result.

## 3. Managing teams (Teams tab)

Works exactly like Players, with its own **New Team**, **Edit**, and **Delete**
toolbar and the same pop-up editor — a team is just a name plus two optional
descriptive fields.

1. Click **New Team**. A **New Team** window opens.
2. Enter the **Team Name** (required).
3. Optionally fill in **Division** (a short number or alphanumeric code, e.g. "1"
   or "A") and **Location** (the name of the pool hall the team plays out of).
   Neither is used in scheduling or seeding — they're informational, shown in
   the Teams grid for your own reference.
4. Click **Save** (or **Cancel** to discard).

Edit and delete work the same as on the Players tab: **Edit** (or double-click) a
selected row to change it, and **Delete** selected rows after confirming. A team
that is entered in a tournament can't be deleted.

Teams are only usable as entrants in formats that support them (see below).

## 4. Creating a tournament (Tournament Settings tab)

This tab holds the entire "create a new tournament" form.

1. **Name** — whatever you want to call the event.
2. **Event date** — the day the event is actually played, defaulting to today. Typed in
   your own date format (e.g. 12/8/2026). It is what the [exports](#exporting-and-printing)
   print, so a sheet handed out at the event carries the right date even though the
   tournament was set up a week earlier. Leave it empty if the date isn't settled; exports
   then say the date wasn't recorded rather than guessing. **Edit Tournament** reopens it
   with the saved date. On a tournament that is already running or finished, correct the date
   with the **Event date** box on the Tournament tab instead (see
   [Section 5](#exporting-and-printing)) — **Edit Tournament** is only offered before the first
   match starts.
3. **Game** — 8-Ball, 9-Ball, or 10-Ball. This is a label only; it doesn't change any
   scoring or bracket logic.
4. **Format** — pick one of the six formats (see [Section 7](#7-the-tournament-formats-explained) for full rules on
   each):
   - Single Elimination
   - Double Elimination
   - Modified Single Elimination
   - Round Robin
   - Ring Game
   - Chip Tournament
5. **Use Teams** checkbox — appears only for Single Elimination, Double Elimination,
   and Modified Single Elimination. Check it to run the event with Teams as entrants
   instead of individual Players. (Round Robin, Ring Game, and Chip Tournament are
   Players-only.)
6. **Seed by rating** — appears for Single/Double Elimination and Round Robin when
   using Players (not shown for Modified Single Elimination, which always seeds
   randomly, and not shown when Use Teams is checked). Choose which rating
   (Fargo/TAP/APA 8-Ball/APA 9-Ball) to seed entrants by. Players with no rating on
   file are seeded last. If you don't need seeding to matter, any choice is fine —
   entrants with no ratings at all will simply seed in name order.
7. **Number of tables** — required for every format except Ring Game. This is how
   many physical tables you have available; matches can't be started until the
   tournament has this many tables (you can also add more later from the
   Tournament tab).
8. Format-specific setup fields appear automatically:
   - **Ring Game**: Game type (9-ball or 10-ball), Buy-in ($), 5-ball payout ($), 9/10-ball payout ($).
   - **Chip Tournament**: Starting chips per player. Optionally tick **Assign
     starting chips by skill rating** to give stronger players fewer chips: pick a
     **Rating** (Fargo/TAP/APA 8-Ball/APA 9-Ball) and add one or more **chip ranges**
     (a Min, a Max, and the Chips for that band — leave a bound blank for open-ended,
     e.g. "650 and up" or "under 450"). Ranges are checked top to bottom and the first
     one a player's rating falls into wins; a player with no rating in that system (or
     who fits no range) gets the plain "Starting chips per player" value above. Each
     player's chips are locked in when you create or save the tournament, so later
     edits to a player's rating won't change an already-running event.
8. **Entry fee and prize payouts** — appears for every format except Ring Game (its own
   buy-in model) and Modified Single Elimination (a no-prize qualifier).
   See [Section 6](#6-entry-fees-and-prize-payouts) for the full explanation; this is
   where you set the entry fee, the tournament host's cut, and how the remaining
   prize pool is split across finishing places.
9. **Entrants** — a checklist of your Players (or Teams, if Use Teams is checked)
   to include. Check everyone who's playing. Click **Refresh** if you added a
   player/team on another tab and don't see them yet. The panel stretches to fill
   the window, resizing as you resize the app; the list itself scrolls once it has
   more entrants than fit. While **Seed by rating** is showing a system, each
   Player's checklist entry shows their rating for that system (e.g. "Alice
   Anderson (Fargo: 700)"), or a dash if they don't have one on file - this is the
   same rating that will later appear next to them in the bracket. When **Use
   Teams** is checked, each Team's entry likewise shows its Division and/or
   Location alongside the name when either is set (e.g. "Sharks (Div A · Corner
   Pocket)"), so you can tell similarly-named teams apart at a glance.
10. **Filter panel**, to the right of the Entrants checklist - narrows down a long
    roster without changing who's checked (filtering only hides rows, it never
    unchecks anyone already selected):
    - **Individual Players**: search by name, plus a min/max range on whichever
      rating "Seed by rating" currently has selected (players with no rating in
      that system are hidden while a range is set).
    - **Teams**: search by name, plus **Division** and **Location** drop-downs
      populated from whatever values are actually on your Team roster. Pick
      "(All)" on either to stop filtering by it.
11. Click **Create Tournament**.

Entrant count requirements:

- **Double Elimination** accepts any count of 2 or more. The bracket runs at the
  largest power of 2 that fits (2, 4, 8, 16, 32...) and is never padded with byes;
  the lowest seeds beyond that size wait on a **waitlist** (shown on the Tournament
  tab) until enough more entrants join to fill the next power of two. Waitlisted
  entrants don't play or pay an entry fee until they're admitted.
- **Modified Single Elimination** requires a count that divides into independent
  brackets of 6-8 entrants: 6-8 for one bracket, 12-16 for two, 18-24 for three, and
  so on. Counts that would leave a bracket with fewer than 6 (namely 9, 10, 11 and 17)
  are rejected.
- Single Elimination, Round Robin, Ring Game, and Chip Tournament accept any entrant
  count (2 or more).

If you pick an unsupported count, the app tells you exactly what's required instead
of creating a broken bracket.

Once you click **Create Tournament**, the app switches to the **Tournament** tab
automatically and opens your new tournament — there's no need to switch tabs
yourself.

## 5. Running a tournament (Tournament tab)

The left column lists every tournament you've created — click one to select it and
work with it on the right.

### Tournament status: Not Started, In Progress, Completed

A Single/Double/Modified Single Elimination or Round Robin tournament starts out
**Not Started** the moment you create it — its bracket/schedule already exists (so
you can review the matchups) but nothing is locked in yet. It becomes **In
Progress** the instant you click **Start** on its very first match, and
**Completed** once the champion is decided. Ring Game and Chip Tournament skip
straight to **In Progress** on creation, since there's no separate "not started"
phase for them.

While a tournament is still **Not Started**, two things are possible that stop
being available the moment its first match starts — see **Reshuffle Bracket** and
**Editing a tournament's settings** below.

### Filtering the list by status

Above the list is a **Status** drop-down. Leave it on **All** to see every live
tournament, or pick **Not Started**, **In Progress**, or **Completed** to show only
tournaments in that state. **Archived** is different: it shows only the tournaments
you've put away (see below), and archived tournaments are left out of **All** and of
the three status choices. This just hides rows from view — it doesn't change or
delete anything, and any selection you had is untouched when you change the filter.

### Archiving and restoring a tournament

The recoverable way to get a tournament off the list is **Archive**, beside **Delete
Tournament**. It hides the tournament from the list and takes it off the board (so the
Display window stops showing it), but it keeps the tournament and every result
exactly as it was — bracket, matches, tables, entrants and scores are untouched, and
nothing is copied or rebuilt. A confirmation runs first.

To find it again, set the **Status** filter to **Archived**; selecting it there loads
it back onto the board for viewing or exporting. Click **Restore** to clear the
archive and put it straight back into the normal list, exactly as it was. Use this
for a mis-click on the wrong row, a tournament you want out of the way for now, or a
finished event whose results you still want on file.

### Locking a finished tournament

When an event is finished and its results are final, click **Lock** on the Tournament
tab (with a confirmation). A locked tournament will not accept any change: results,
scores, the event date, tables, entry fees, published round starts and the Ring Game
and Chip Tournament buttons are all refused, and the status line says why. The list
shows **Completed · Locked** beside its name, a banner under the event date says the
record is read-only, and the finished matches no longer offer **Reopen**.

Only a **Completed** tournament can be locked, so a board that is still being played
can't be frozen by mistake. To make a correction, click **Unlock** (also confirmed),
correct the result, then lock it again. The lock is saved with the tournament, so it
survives closing and reopening the app. Archiving and exporting are not edits: a
locked tournament can still be archived, restored and exported.

### Deleting a tournament

**Delete Tournament** is the permanent option: select a tournament in the left-hand
list and click it (below the list) to remove the tournament for good. You'll be asked
to confirm first — deletion can't be undone, so **Archive** is the better choice when
you only want the tournament out of the way. Deleting removes the tournament along
with its bracket, matches, tables, and entrant list, but it does **not** delete the
Players or Teams themselves (they stay on their rosters for use in other
tournaments). The button is disabled until you've selected a tournament.

### Duplicating a tournament for next week

**Duplicate** creates a new tournament from the selected one, so a weekly league doesn't have to
re-enter the same setup and roster every week. It copies the game and format, the tables (same labels
and count), the entry fee, host fee and payout places, the sudden-death limit, and the full roster
(players or teams), plus a Ring Game's buy-ins or a Chip Tournament's starting chips and skill ranges.
It then draws a fresh bracket or schedule for that field - keeping the source's seed order where the
format has a seeded board, and a new random draw for Modified Single Elimination.

Nothing that was played is copied: no matches, scores, results, entry money, withdrawals or game log,
and no published round start times. The copy is named after the original with "(copy)" on the end,
starts **Not Started**, and opens on the board; use **Edit Tournament** to rename it or change any
setting before play.

### Editing a tournament's settings

While the selected tournament is still **Not Started**, an **Edit Tournament**
button appears next to **Delete Tournament**. Clicking it reopens the tournament on
the Tournament Settings tab, with every field (name, game, format, teams, seeding,
table count, entry fee/host fee/payout places, and the entrant/team checklist)
pre-filled from its current settings — the **Create Tournament** button is replaced
with **Save Settings** while you're editing. Changing anything and clicking **Save
Settings** rebuilds the tournament's entrants, tables, and bracket/schedule from
scratch, exactly as if you'd created it fresh, but keeps it as the same tournament
(nothing new appears in the list) — the app then switches back to the Tournament
tab automatically. Once any match has started, editing is no longer offered, since
the field is locked in for the rest of the event.

### Changing the money after the start

**Money...** on the Tournament tab opens the entry fee, the host's cut and the paid places in their
own window, and it stays available at every status - including while the tournament is running and
after it has finished. It is the one part of the setup that is not frozen at the first match, because
a late entry or a hand-out often corrects it.

Saving writes only those three values. The entrants, the tables, the bracket, the published round
starts, the scores and the recorded results are not touched, so the event keeps being played exactly
as it was. The window shows the total entry fees, the host's cut and the prize pool as you type, and
the Prize Payouts panel and the Entries & entry fees header re-read the moment you save.

**Prizes paid** lists every place that pays money now - the place, who holds it and what it pays -
with a **Paid** tick. Tick it when the money has been handed over; it is saved at once, on the person
who received it, so closing the window keeps it. Because of that the close button reads **Cancel**
only until the first tick - then it reads **Close**, and a line under the list says the ticks are
kept and only the fee, the host cut and the places wait for **Save money**. The Prize Payouts panel and the Display
window then show that row as "(paid)".

Untick a place to take the tick back. The record stays: the amount, the day and time it was paid
and when the tick was cleared are kept on the person, and the note under the row says "tick
cleared". The row's note shows the time too, so two prizes paid in one evening read apart. A
mis-click therefore cannot erase a hand-out. Ticking the place again records a fresh payment. When a
fee or place change makes the place worth a different amount than the one on record, the row also
shows both - "recorded $24, now $30" - so a shortfall is visible without reading the note. The
difference is not paid by itself: the record only says what was given. The
window's warning names a taken-back record as well, so it is not lost before you save.

The window works from the keyboard as well as the mouse. **Alt+E** jumps to the entry fee, **Alt+O**
to the host fee, **Alt+P** to the number of payout places and **Alt+S** saves; **Esc** cancels or
closes. A screen reader names each **Paid** tick with its place, the person and the amount, and each
place percentage box with its place, so a listener knows which row is which.

A **Still to pay** line under the paid list gives the pay table its number at the end of the night.
It names every place that is not ticked, with the amount it pays now, and adds the entry fees still
short of the fee typed - for example "Still to pay: 1st place ($24), 2nd place ($12) and $30 in entry
fees from 3 entrants - $66 in all". Ticking a place, or collecting a fee on the roster, takes it off
the line at once, and a new fee moves the entry-fee figure as you type. The line hides while nothing
is owed. A Round Robin or Chip
Tournament lists its places as soon as its standings exist; an elimination bracket lists them once its
final has been played, because until then there is no finishing order to pay.

The window asks you to look again before you save when money may already have moved:

- Places **already ticked as paid** are named, with the person and the amount, at any status - so a
  prize paid during the evening is called out while the event is still running. The change does not
  adjust money already handed out.
- Places whose tick was **taken back** are named too, with the day the tick was cleared, because the
  record of that hand-out is kept.
- A **finished** event with nothing recorded still warns that its places may already have been paid
  out.
- Entry fees **already ticked as paid** are named too. They stay on each entrant; the new fee changes
  only what is still to collect.

Ring Game (its own buy-in ledger) and Modified Single Elimination (no prize pool) do not offer the
button, and a locked tournament hides it - unlock it first.

### Publishing the live round's start

The live-round panel above the bracket carries its own **Round start** box, so a round's
official start can be published or corrected from the screen you run the bracket from — no
trip back to Tournament Settings, and it works while the tournament is running (when **Edit
Tournament** is no longer offered). Type the start the same way as on the settings form
("3/14 9:00 AM") and click **Save**, or press Enter. It is saved immediately onto that
round's own schedule entry, and the countdown here and on the Display window follow it; a
round that never had a published start gets one. Clear the box and save to withdraw the
published start, which puts the panel back to "not published" with no sudden-death time.
Text that isn't a date/time is rejected in red beside the box and nothing is saved.

**Moving a start takes the later rounds with it.** When a start that is already published is changed
on either of these boxes, every later printed round that already has a start moves by the same
amount, so the gaps you laid out between rounds are kept: pushing Losers Round 2
back an hour pushes Final Four and the Bracket Final back an hour too, and the Display's schedule
strip shows the new times as soon as you save. A later round with no start yet stays unscheduled, and
rounds before the one you moved are left exactly where they were. The status line says what followed
along, e.g. "Losers Round 2 now starts 3/14 4:00 PM - 2 later rounds moved with it."

Underneath the live panel, **UPCOMING ROUND STARTS** lists every printed round still ahead of the
live one that has matches left to play, in sheet order. Each row carries its own box and **Save**,
so the whole printed schedule can be typed in before its rounds arrive - a start published there is
saved onto that stage's own schedule entry, and is already in place the moment the round becomes
live, instead of making you wait for each round to come up. A round that has already been played
out early drops off the list, and rows come and go as the live round moves on. The same rules apply
as the live box: Enter saves, a blank box clears the published start, and text that isn't a
date/time is rejected on that row alone with nothing saved.

### Tables

The **Tables** row along the top shows how many tables you've added (e.g. "Tables: 4").
Click **Add Table** to add another one on the fly (useful if a table frees up from
another event, or you under-counted at creation). Picking a table for a match in the
bracket/round view below is saved the moment you pick it — there's no separate save step,
and the pick is still there when you come back to the tournament or reopen the app.

### Reshuffle Bracket

For Single/Double/Modified Single Elimination and Round Robin, a **Reshuffle
Bracket** button appears next to **Add Table** while the tournament is still **Not
Started**. Clicking it re-draws the bracket/schedule from a completely random
shuffle of the same entrants — regardless of whether the tournament was set up to
seed by rating, the reshuffle always ignores that and draws 100% at random.
Reshuffle as many times as you like right up until the first match is started;
after that, the button disappears and the matchups are locked in for the rest of
the event.

### Adding entrants after creation

If the tournament hasn't had any match/game actually start yet, an **Add Player:**
or **Add Team:** picker appears (whichever the tournament uses) — pick someone from
the dropdown and click **Add**. For Single/Double/Modified Single Elimination and
Round Robin, adding an entrant regenerates the whole bracket/schedule from scratch,
so do this only before play begins. Once a match has started, this row disappears —
entrants are locked in for the rest of the event.

### Withdrawing an entrant (forfeit)

When someone leaves - a no-show at check-in, or a player who walks out mid-event - you don't have
to invent a score to get them off the board. Open **Entries & entry fees** above the bracket, find
their name and click **Withdraw**. Every match they had left to play is recorded as a **forfeit**:
their opponent takes it and moves on exactly as though they had won, the box says "Forfeit - no
score", and nothing pretends the match was played.

- The entrant stays in the field (and their entry fee stays in the prize pool), so the standings and
  Final Results still show where they finished.
- In Double Elimination a withdrawal can reach more than one match: losing the walkover drops them
  into the losers bracket, which is another match they can't play, and that one is forfeited too.
  A match that only appears later - once an opponent's other result comes in - is settled the same
  way, so a walkover never sits on the board waiting for someone who has gone.
- A match involving a withdrawn entrant can't be started, and in Round Robin every match they had
  left is forfeited at once.
- **Reinstate** puts a mistakenly withdrawn entrant back in the field. Matches already recorded as
  forfeits stay recorded - reopen one with its box's **Reopen** button to put it back on the board.
- Withdrawing is refused once the tournament is complete: reopen the deciding match first, so a
  finished event's placements and prizes can't change by accident.

### Waitlist (Double Elimination)

A Double Elimination bracket always runs at the largest power of two that fits the
field (2, 4, 8, 16, 32...) and is never padded with byes. When the entrant count falls
between two of those sizes, the extra entrants — always the lowest seeds — go on a
**Waitlist** instead of playing:

- A **Waitlist** panel under the bracket lists every waiting entrant by name. It only
  appears when someone is actually waiting.
- Waitlisted entrants are drawn no matches, take no finishing place in the Final
  Results, and their entry fee isn't counted in the prize pool — they haven't played,
  so they don't change the money.
- To admit them, keep adding entrants with the **Add Player:**/**Add Team:** picker
  until the field reaches the next power of two. With 9 entrants, 8 play and 1 waits;
  anything from 10 to 15 still plays an 8-player bracket (with 2 to 7 waiting), and at
  16 everyone plays and the bracket is regenerated at that size.
- This only works before the first match starts. After that the field is locked and
  the waiting names stay listed for the rest of the event but can no longer be brought
  in.

### Official round start times and sudden death (Modified Single Elimination)

The APA runs a team tournament by round, not by match: every grouping plays a printed
round at the same published time. On the Tournament Settings tab, while creating (or
editing a **Not Started**) Modified Single Elimination tournament, the **Official round
start times** section lists its six printed stages - Tournament Start, Losers Round 1,
Winners Round 2, Losers Round 2, Final Four, Bracket Final. Type the local date and
time each round officially starts, e.g. `3/14 9:00 AM`; the sudden-death time beside
each row is that start plus the tournament's normal time limit, shown live as you type.

Sudden death after (minutes) is the normal time limit for a round. The APA's published
limits are prefilled as soon as you pick the format and again when you change the game - **8-Ball** sudden death at 3 h 45 m into
the match, **9-Ball** at 3 h - and a Tournament Director may publish a different time
for the event; clear the box to turn sudden death off. From the sudden-death time on,
the APA's rules apply to any of that round's matches still on a table: in 8-Ball each
remaining individual match starts with a rack worth two team points (then a one-point
rack if that did not decide the team match), and in 9-Ball every point earned counts
double (each ball two points, the 9-ball four). Those scoring rules are applied at the
table - the app publishes the deadline, so the director and the Display board agree on
when sudden death begins. The Display window shows the same round schedule above Now
Playing, and calls the round being played live at the top of the board, counting down to
its sudden-death time (see [Section 8](#8-the-display-window)).

### Playing an elimination bracket (Single/Double/Modified Single Elimination)

The bracket displays as a tree. Single Elimination runs left to right, one column
per round.

Double Elimination and Modified Single Elimination draw **one board in two bands**, both
read left to right. The first round belongs to neither side yet: the whole field plays it, so
its column is headed **Tournament Start** and the **Winners Bracket** heading begins above
round 2, where the winners bracket proper starts. From there the winners bracket is the top
band: every round one column further right, ending at the winners final. The Losers bracket
hangs underneath as a second band, headed **Losers Bracket**. Its first round takes the
tournament start's losers but is round 2 of the event, so it lines up under the winners side's
first round and not under the Tournament Start column; every later losers round is a column
further right from there - a loser's fall is still a short drop down the gap beside the match
they lost, not a long diagonal across the board - ending at its own final and then climbing
right into the Grand Final, which is the last column on the board. The two
kinds of line leave a box by different sides, so they can be told apart at a glance: a player who
**won** leaves the right edge of the box they played in, while a player who **lost** leaves the
bottom edge and joins their next match at its left edge. In
Double Elimination the Losers-side champion is then handed across into the **Grand Final**
in the far-right column, level with the winners final; if the losers' champion wins it, the
reset rematch appears in the next column to its right. In Modified Single Elimination a
pod's Final Four and Bracket Final simply continue the winners columns, level with the round
their players come from.

Each match box shows both entrants (with their seed number, if seeded) and a score
field for each. If the
tournament was seeded by a rating (see [Section 4](#4-creating-a-tournament-tournament-settings-tab)), each entrant's rating for that
same system also shows next to their name - in this bracket view and on the
[Display window](#8-the-display-window). Random-draw and Team tournaments show no rating, since
none was used to seed them.

**The View picker** next to it (Tournament tab and [Display window](#8-the-display-window) alike) reads
a double-elimination board one band at a time: **Whole bracket**, **Winners bracket** or **Losers
bracket**. A band view is that band alone - its boxes, its round headings and the lines between them -
slid into the top-left corner with the canvas trimmed to it, so a 32-entrant losers bracket fills the
screen instead of opening below the winners side. The Grand Final belongs to neither band (it is where
the two meet, level with the winners final), so it stays in the whole-bracket view. A
single-elimination board has only one band, so the picker does not appear there.

**Unfinished only** (in the bracket toolbar, and in the [Display window](#8-the-display-window) too)
takes every finished match off the board, leaving just the matches being played now and the ones
still to come. A round whose matches have all finished loses its place entirely: its heading goes and
the columns after it slide against the ones before, and the rows a finished match filled come out of
the height the same way, so the board **shrinks to what is left** and sits in the top-left corner
instead of floating partway down the space the played part used to fill. Every line still lands on the
box it joins, and nothing is squashed: the matches left keep their order and their rows' spacing.
Works inside a band view too, so a losers bracket can be read as just its remaining matches. Untick it
for the whole bracket again.

The bracket draws winners progression **solid** and every place-through line **dashed** - a loser
falling into the consolation bracket, and a consolation winner's hand-off into the semifinals or
grand final. That keeps the two flows apart once the whole board is scaled down to fit a screen,
where all the lines are thin and a solid-only tree turns into one grey field. The
[Display window](#8-the-display-window) draws the same board the same way.

**Click a match to trace it.** The box you clicked gets an accent ring, and its whole path stays
lit while the rest of the board fades back: the two matches that fed it, the winner's route on
towards the final, and the loser's dashed drop through the consolation bracket. That turns a big
board into one entrant's story - useful when someone asks "how did I get here?" and you would
otherwise be squinting at a field of identical lines. Click the same match again, or click the
empty space between boxes, to show the whole bracket again. Two things deliberately don't disturb
the trace: typing in a score box (that click belongs to the score) and dragging to pan (a drag is
not a click). The [Display window](#8-the-display-window) offers the same trace, so a match can be
followed on the projector while you keep working on this tab - the two windows trace
independently.

To play a match:

1. In the match's box, pick a **table** from the dropdown and click **Start**.
   - The dropdown only lists tables no other unfinished match holds, in numerical order
     (Table 1, Table 2, ...): a table in play is gone until its match finishes, and a
     table already picked for another match is gone even if that match hasn't started yet.
   - The pick is saved as soon as you choose it, so it survives reselecting the
     tournament - you can set tables for a whole round before starting any of them.
   - **Clear** beside the picker takes a pick back before the match starts: the box goes
     back to unassigned and the table is available to every other match again. The picker
     itself has no blank entry - the table it shows is the one it holds - so this is the way
     to give one up if you picked the wrong table, or the match isn't ready to play after all.
   - You can't start a match without picking a table, and **Start refuses a table another
     unfinished match already holds** even when that match hasn't begun - the status line names
     it ("Table 3 is already picked for Ann Lee vs Ben Baker - clear that pick or pick another
     table there before starting this match."). Clear that pick (or give it another table) to free
     it, or pick a different table here.
2. While in progress, the box shows the table it is running on **as a picker**, a live running
   timer (mm:ss) and a **Finish** button - so the number at the top of the box, its table and
   its clock read as one line when you call the match out ("Match 12, Table 3"). Choosing
   another table there **moves the match** - useful when a table breaks or a match has to shift
   mid-rack - and the move saves immediately, leaves the clock and start time alone, and takes
   the old table back into every other box's picker.
3. Enter both players'/teams' scores in the score boxes, then click **Finish**.
   - The winner is highlighted (bold, accent color) in the bracket immediately, and
     they automatically advance to their next match.
   - The box now shows "Finished in mm:ss" underneath — the match's final duration.
   - A score that can't be a result is refused before anything is recorded: a tie ("A match cannot
     end in a tie; one player must win.") and a negative number. A score far above the range the
     game is played to - say 51 in an 8-Ball race - is questioned first, so a stray digit doesn't
     quietly decide the match; say no and the match stays in progress with its boxes as they were.
4. Repeat for every match until a champion is decided. The tournament's status
   updates automatically once the final is complete.

### The round table sheet

Above the board, the **round table sheet** gathers the round the board is up to into one list, so a
whole round can be assigned tables and started without hunting for boxes across the bracket. It is
there for every format with rounds (the elimination brackets and Round Robin) and follows the round
by itself: when the round's last match finishes, the sheet moves on to the next one.

- **The matches, in match order.** Every match still to play in the round, numbered as the round
  prints them (M1, M2, ... - the APA match numbers on a modified board). A finished match drops off
  and leaves its number behind rather than renumbering the rest. Each row carries the table picker and
  **Start**, so a round can be laid out table by table from top to bottom; a match already on a table
  shows that table and its running clock instead.
- **The table strip.** One chip per table above the list, marked **free**, **picked** (amber - a match
  still to start holds it) or **live** (accent - a match is being played on it), with the players on
  it. The next free table reads off the same panel as the matches waiting for one.
- **The summary** at the right ("7 to play · 1 on a table · 11 tables free") says how much of the
  round is left and how much of the room is in use.
- **Assign tables** fills the round in one action: every match still to start, in match order, takes
  the next free table, and the whole batch is saved at once. A table already picked on a row stays
  with that match - assigning never shuffles a pick you made - and if there are fewer free tables
  than matches, the rest keep waiting and the status line says how many. Clear a pick or free a table
  (as matches finish) and click it again. The per-row pickers remain for a one-off change.

A pick or a Start on the sheet is the same pick and Start as on the match's own box - the same table
rules, the same save-on-pick and the same exclusivity - and the board updates with it.

### Moving and zooming around the bracket or schedule

A bracket — or, for a Round Robin, the row of round columns — too big for the screen can be moved
and resized without losing your place:

- **Zoom** with the **−** / **+** / **Reset** buttons on the toolbar, the **mouse wheel**
  over the content (each notch is 10%, and it zooms about the point under the pointer, so
  the match you're looking at stays put), or **Fit** to fit the whole thing on screen —
  whichever of the bracket or the round columns is showing.
- **Pan** by pressing the left button on the empty space between boxes and dragging — the
  content follows the pointer. The **middle mouse button** drags from anywhere, including
  over a match box.
- A drag that starts on a score box, the table dropdown or **Start**/**Finish** belongs to
  that control (so you can still select the text in a score box), and the wheel only zooms
  when the pointer is over the bracket itself. Both gestures are display-only: nothing about
  the tournament changes.

The [Display window](#8-the-display-window) has exactly the same controls, wheel-zoom and
drag-to-pan on its bracket and Round Robin schedule, so the two windows behave identically.

### Correcting a finished match

Every completed match box has a **Reopen** button (byes have none — they're filled in
automatically from the field size and never have a score to fix). Clicking it puts the
match back in play with its scores still in the boxes, so you only have to change the
number that was entered wrong and click **Finish** again. The tournament goes back to
In Progress while you do it, so it stops claiming a champion. The box shows the duration the
match was **recorded** at ("Recorded 04:12") instead of a live timer — the time it spent on the
table is history, so it neither starts counting again from the original start time nor grows
while you take as long as you like over the correction.

Reopening on its own changes nothing else: every later match stays exactly as it was played.
What happens next depends on the corrected score. If it leaves the **same winner** (a typo in
the losing score, say), nothing downstream moves at all — the final stays played, its winner
stands, and the tournament goes straight back to Completed when you click Finish.

If the corrected score makes the **other player win**, then every later match that depended
on the old result can no longer be trusted: it is cleared — transitively up the bracket, and
in Double Elimination through the losers bracket as well. Those boxes fall back to the players
who are still known (TBD for the rest), and the matches are re-created as **Scheduled** as the
corrected result works its way forward again. The status line tells you how many matches were
cleared.

If one of those later matches is **being played right now** (it's in progress on a table),
reopening asks first — a **"Correct a finished match?"** confirmation naming the match by
table and players and saying only a changed winner costs it ("The match in progress (Table 2:
Ann Lee vs Ben Baker) depends on this result. If the corrected score changes the winner it
will be stopped..."). Choose **No** and nothing at all changes. Choose **Yes** and the match is
reopened; the running match plays on until you click Finish, and only if the corrected score
does change the winner is it stopped: its box goes back to the players who are still known plus
TBD, its table is freed, and the status line reports what happened ("...which has been
stopped") so nobody discovers a stopped match by finding an empty table. It comes back as a
fresh Scheduled match once the corrected result reaches it, and has to be started again.

Everything downstream recomputes from the corrected result: the bracket advances the
right entrant, Round Robin standings are re-ranked, and Final Results and prize payouts
follow the new places. A changed Double Elimination Grand Final result also discards the
decider it had created (it's re-created if the corrected score calls for one again); an
unchanged one keeps that decider and the result already recorded in it.

Double Elimination: a loss doesn't eliminate you the first time — you drop to the
Losers side and keep playing until you lose there too. If the Losers-side champion
beats the Winners-side champion in the Grand Final, there's one more rematch (a
"bracket reset") to decide the tournament, since the Winners-side champion hasn't
lost yet.

Modified Single Elimination: see [Section 7](#7-the-tournament-formats-explained) for the exact structure — every
entrant gets at least two matches, but it moves faster than full Double Elimination.
Each group of 8 is its own independent bracket with its own winner, so the tournament
ends with one winner per bracket (no single overall champion, no prize pool); the
winners are listed as "Qualified" in the Final Results.

If the tournament has prize payouts configured, a **Prize Payouts** panel appears
below the bracket once the champion and runner-up are decided (see
[Section 6](#6-entry-fees-and-prize-payouts)).

### Playing a Round Robin

Instead of a bracket tree, you get a set of round columns — every entrant plays
every other entrant exactly once across the tournament. Start/Finish/timer and
score entry work exactly the same as elimination matches. A live **Standings** panel
above the bracket area shows rank, wins, losses, point differential, and games-won
%, updating after every reported result. The champion (the #1 standings row) is
announced automatically once every scheduled match is complete.

A finished match can be corrected the same way as a bracket match: click **Reopen** in
its box, fix the score and click **Finish**. The standings (and any prize payouts) are
re-ranked immediately from the corrected result, and the tournament re-completes once
every match is finished again.

### Running a Ring Game

Ring Game has no bracket — it shows a status line ("Rack N · Pot $X · Up: [player]")
and a row of player cards in rotation order, with the current shooter's card
outlined and any cashed-out player's card dimmed.

- **Made the 5** — the current shooter pocketed the 5-ball: they're paid the 5-ball
  payout, and play continues (they stay at the table).
- **Made the 9/10 (rack over)** — the current shooter pocketed the 9-ball (in 9-ball
  games) or the 10-ball (in 10-ball games): they're paid the 9/10-ball payout, the
  rack ends, and the break passes to the next player in rotation.
- **Miss / Next Player** — the shooter's turn ends without a payout; the turn passes
  to the next active player.
- **Cash Out** (on a player's card) — that player leaves the game and their final net
  win/loss is locked in.

The session ends automatically as soon as only one player remains, **or** the moment the
pot has been fully paid out (the last money-ball payout that takes it to $0) — whichever
happens first. Ending on an empty pot is normal for a ring game where all the buy-in money
has been won; the Ledger keeps every payout, so the final totals stay readable.

A payout can never exceed what's actually in the pot. If the pot holds less than the
configured 5-ball or 9/10-ball payout (a small field, or earlier payouts already
drained it), the shooter is paid the remaining pot instead — the status line says the
payout was capped — and the session ends with the pot at $0, so the ledger never goes
negative.

A **Ledger** grid below lists every player's buy-in, total winnings, and net
result — the money always balances (everyone's net sums to the pot still on the
table).

### Running a Chip Tournament

Chip Tournament also has no bracket. A status line shows how many players remain,
how many chips everyone started with (or that chips were assigned by the chosen
rating, when starting chips were set by skill), and the pot. Below that:

1. Click **Shuffle & Seat Players** once, before the first game. This randomly
   orders every player and seats them two-per-table at however many tables you
   set up; any players left over wait in the **Next Up** queue. You can click it
   again to re-shuffle (or to pick up a table you added late) right up until the
   first game is recorded — after that it's no longer available.
2. Each table shows its two current players as a card. When one of them wins,
   click the **Wins** button next to their name.
3. The loser drops one chip; the winner's chip count doesn't change and they stay
   at that table. If the loser still has chips, they go to the back of the Next
   Up queue and the next player in line takes their seat. A player who hits zero
   chips is eliminated and locks in a finishing place — their seat is filled from
   the queue instead. Once the queue is empty, any tables left with only one
   player are paired up with each other so no one waits forever.
4. **Adjusting a player's chips.** While the tournament is in progress, each row of
   the standings grid has **−** and **+** buttons in an **Adjust** column. Use them
   to remove a chip (a penalty) or add one (a player who "buys" or is awarded a
   chip). You can't take a player below zero chips; adding a chip to a player who
   was just eliminated brings them back into the tournament. The board, standings,
   and eliminations all update immediately. (The buttons disappear once the
   tournament is over.)

The **Next Up** list (operator screen) always shows who's waiting and in what
order, so you know who to send to a table next. The **standings grid** updates
live after every game: finishing place, player, current chip count, games won,
and win percentage. If prize payouts are configured, a separate **Prize Payouts**
panel below shows what each finishing place wins (see
[Section 6](#6-entry-fees-and-prize-payouts)). The tournament completes automatically once one player is left holding
chips — they're the champion.

### Exporting and printing

**Export...** (at the bottom of the left column, beside Edit Tournament) writes the
selected tournament out as a printable page or as spreadsheet files.

Tick the sections you want. A section this tournament doesn't have is greyed out with
the reason:

- **Final results** — every entrant's finishing place and prize, exactly the list the
  Final Results column shows. Only available once an elimination bracket has completed
  (Round Robin and Chip Tournament always have a finishing order).
- **Payouts** — the pay table as a sheet: every place that pays a prize, what it pays,
  what was recorded as paid and the day and 24-hour time it was recorded (with "taken back"
  when the tick was cleared). Reads the same payouts the money window lists, so the sheet and the
  screen agree. Available once a place has a prize to pay; print it and keep it for the
  night's records.
- **Standings** — the live standings table: wins/losses and games for Round Robin,
  buy-in/winnings/net for Ring Game, chips and place for Chip Tournament. Elimination
  brackets have no separate standings — their finishing order *is* the Final Results.
- **Round table sheet** — the round being played, match by match: its number, who
  plays, the table it is on, and whether it is still to play or in progress. Available
  while the round has something left to play. This is the sheet to print for the room.
- **Table history** — what each table did in the event: how many matches it ran, its
  average match length in whole minutes, and how many of its matches had their result
  reopened to correct it (counted as a dispute). It reads the table every finished match
  keeps, and measures length by the same rule as the PACE projection, so a forfeit or a
  match stopped seconds after it started does not drag the average down. A match counts as
  one dispute however many times it was reopened. Available once a match has been played
  on a table; a table that has run nothing is still listed, with a blank average.

Then pick a format:

- **Web page (printable)** writes one self-contained `.html` page: the tournament
  name, format, game, event date, and every ticked section as a table. It opens in your
  browser when the export finishes (untick that if you'd rather it didn't), and **Ctrl+P**
  prints it. The print styles keep each section together on a page and drop the on-screen
  hint line.
- **CSV (spreadsheet)** writes one `.csv` file per ticked section, beside the file you
  choose and named after it — `...-final-results.csv`, `...-standings.csv`,
  `...-payouts.csv`, `...-round-sheet.csv`, `...-table-history.csv` — so a spreadsheet
  opens each one as its own table instead of several tables crammed into one sheet. The files are UTF-8 with a byte-order mark (Excel
  reads accented names correctly) and any cell containing a comma or quote is quoted the
  standard way.

Both formats carry the **event date**, not the date the tournament was created — see
[Section 4](#4-creating-a-tournament-tournament-settings-tab). A tournament that never
recorded one exports the creation date and says so on the page.

The **Event date** box beside **Export...** sets or corrects that date at any point in the
event's life — while it is running, or after it has finished — which is exactly when **Edit
Tournament** is no longer offered. It saves only the date: the bracket, the matches and every
recorded result are left untouched, so a wrong date on a live or completed event can be fixed
without redrawing anything.

## 6. Entry fees and prize payouts

Every format except Ring Game (which has its own separate buy-in and
5-ball/9-ball payouts — see below) and Modified Single Elimination (a no-prize
qualifier — see [Section 7](#7-the-tournament-formats-explained)) can charge an
entry fee and pay out a prize pool by finishing place. This is all configured on the Tournament Settings
tab when you create the tournament:

- **Entry fee ($)** — how much each entrant pays. Next to it, a live **Total
  entry fees collected** readout shows the entry fee times however many
  entrants you currently have checked in the Entrants list below — it updates
  as you check/uncheck entrants.
- **Tournament host fee (%)** — the percentage of that total the tournament
  organizer/host keeps before anything is paid out. Leave at 0 if the entire
  entry fee goes to prizes.
- **Number of payout places** — how many finishing places get paid (e.g. 3 for
  1st/2nd/3rd). Leave at 0 for no configured payouts at all (you can still
  charge an entry fee purely to fund a house cut, with no prizes).
- One **Place N: __%** row per payout place — what percentage of the *prize
  pool* (the total entry fees minus the host's cut) that place receives. A
  live "Total: XX%" hint shows the running sum; the percentages across all
  configured places must add up to exactly 100% before the tournament can be
  created.

Example: 8 entrants pay a $10 entry fee ($80 total). A 12.5% host fee takes $10,
leaving a $70 prize pool. If 1st/2nd/3rd are set to 60%/30%/10%, 1st place
wins $42, 2nd wins $21, and 3rd wins $7.

Payouts are paid as exact dollars - never cents. Each place's share is worked out
in whole dollars and the dollars lost to rounding go to the highest places, so the
funded places add up to the prize pool exactly: a $10 pool split
33.33%/33.33%/33.34% pays $4 / $3 / $3. Because prizes are whole dollars, any
final cents left in the pool after the host's cut (e.g. from a fractional host
percentage like 12.5%) stay with the host instead of being paid out.

Once the tournament is running, a **Prize Payouts** panel (on the Tournament
tab, and mirrored on the [Display window](#8-the-display-window)) shows the
entry-fee/host-cut/prize-pool totals and, once finishing places are known,
each place's payout:

- **Round Robin and Chip Tournament** show live, updating payouts throughout
  the event, since every entrant's finishing place is always known (Round
  Robin from the Standings ranking, Chip Tournament from elimination order).
- **Modified Single Elimination** never shows prize payouts — it's a qualifier
  format with no prize pool. Its Final Results simply list each bracket's winner
  as "Qualified" once the whole tournament is complete.
- **Single/Double Elimination** only show payouts once the
  tournament is complete. The champion (1st) and runner-up (2nd) are always
  exact. For 3rd place and below, a bracket doesn't actually decide a strict
  order among everyone eliminated earlier — for example, both players who
  lose in the semifinals are simply "out in the semifinals," with nothing
  ranking one above the other. In that situation, the app groups tied
  entrants together (shown as e.g. "3rd-4th (tied)") and splits their
  combined payout as evenly as possible in whole dollars, with any extra dollars
  going to the earlier names.

### Collecting the entry fees

The entry fee is what the tournament *charges*; the **Entries & entry fees** panel on the Tournament
tab records what has actually been taken. It lists every entrant with the fee, a **Paid** tick and a
**Withdraw** button, and its header reads e.g. "$360 of $400 collected · 4 unpaid".

- Tick **Paid** when the money is in hand. It saves the moment it is ticked, and the Prize Payouts
  summary line follows: "Entry fees $400 · $360 collected ($40 outstanding) · ...".
- The prize pool is still budgeted from the published fee times the field, so an unpaid or comped
  entrant shows as money still to collect instead of silently shrinking the prizes on screen. An
  overpayment never cancels someone else's shortfall.
- Waitlisted Double Elimination entrants aren't counted: they aren't playing, so their fee isn't part
  of this event's pot - the same rule the prize pool uses.
- A tournament with no entry fee has nothing to tick; the panel simply shows the field size.

### Final Results

Once a tournament completes, a **Final Results** column appears on the right of the
Tournament tab (and on the [Display window](#8-the-display-window)), listing **every**
entrant in finishing order together with any prize their place earned. Unlike the
Prize Payouts panel it appears even when no prizes are configured — the prize column
is simply left blank in that case — so it always works as a plain finishing-order
board. The finishing order is exact for Round Robin and Chip Tournament; for
elimination brackets the champion and runner-up are exact and lower places follow
win/loss record, with tied places shown as a range (e.g. "3rd-4th"). At completion
the Final Results column replaces the Prize Payouts panel, so the same money isn't
listed twice. The same list, the standings and the round sheet can be taken away as a
printable page or CSV with **Export...** (see [Section 5](#exporting-and-printing)).

## 7. The tournament formats explained

### Single Elimination

Classic knockout bracket. Lose once, you're out. Entrants are seeded (by rating, or
randomly if no ratings are set) so that the strongest players/teams meet as late as
possible; if the entrant count isn't a power of 2, top seeds receive byes in the
first round.

### Double Elimination

Same seeded bracket, but losing once drops you to a **Losers bracket** instead of
eliminating you. You're only out once you lose there too. The Winners-bracket
champion and the Losers-bracket champion meet in a **Grand Final**; if the
Losers-bracket champion wins that match, there's one final rematch (since the
Winners-bracket champion hasn't lost a match yet) to decide the tournament.
Works with any number of entrants (2 or more). The bracket always runs at the
largest power of two that fits (2, 4, 8, 16, 32...) and is never padded with byes:
the lowest seeds beyond that size sit on a **waitlist** until enough more entrants
join to fill the next power of two. At that point the whole bracket is regenerated at
the new size and everyone plays. Waitlisted entrants take no finishing place and pay
no entry fee while they wait; adding entrants is only possible before the first match
starts.

APA's **qualifier** format — a shorter, faster alternative to Double Elimination that
still guarantees everyone at least two matches. It's designed to qualify entrants for
a higher-level event: **every group of 8 is its own independent bracket that crowns
its own winner.** The rule is **one qualified winner per grouping of 8**: 16 entrants
produce two, 24 produce three, 32 produce four. Brackets never cross; an entrant plays
only within the bracket they were drawn into, and a bracket below 8 entrants pads with
first-round byes rather than shrinking what a win is worth.

The field is split into as few brackets as possible while keeping each between **6 and
8** entrants, as evenly as it can (16 → two brackets of 8; 20 → 7, 7, 6; 24 → three of
8; 12 → 6, 6). A bracket with fewer than 8 entrants simply has first-round **byes**.
Each bracket plays out on its own:

1. **Round 1 (Winners)** — all 8 slots in the bracket, randomly drawn (not
   rating-seeded), play 4 matches (a slot with no entrant is a bye).
2. **Losers Round 1** — the 4 Round-1 losers play each other. **Lose here and you're
   eliminated** — you've had your two guaranteed matches.
3. **Winners Round 2** — the 4 Round-1 winners (still unbeaten) play each other.
4. **Losers Round 2** — the losers of Winners Round 2 drop down to play the winners
   of Losers Round 1, **crossed over**: the top half's consolation winner takes on the
   *bottom* half's dropped loser, and vice versa. That's how the APA prints its board
   (match 9 is "W of 5 v L of 8", match 10 is "W of 6 v L of 7" — winner of 7 advances
   to 11, its loser drops to 10), and it means a dropped player never goes straight back
   into someone from their own first-round match. Lose here and you're eliminated.
5. **Final Four** — the 2 unbeaten Winners-Round-2 winners each play one of the 2
   Losers-Round-2 winners (match 11 is "W of 7 v W of 9", match 12 is "W of 8 v
   W of 10").
6. **Bracket Final** — the 2 Final-Four winners play for that bracket's single winner.
   **From the Final Four on it's plain single elimination**, with no more consolation
   matches and no bracket reset.

The tournament is complete only once **every** bracket's final is played. There is no
overall champion and **no prize pool** — the winners are simply listed as "Qualified"
in the Final Results (one row per bracket winner). Needs a count that divides into
brackets of 6-8 (6-8, 12-16, 18-24, 25-32, ...); 9, 10, 11 and 17 are rejected because
a bracket would fall under 6.

Note: within a bracket with fewer than 8 entrants, the first-round byes are placed
randomly (they fall on random entrants and reshuffle whenever the bracket is
reshuffled) and spread across the bracket's four round-1 matches rather than clustered.

Every box on the bracket is tagged with **the match number the APA prints in that
slot** - 1-4 for Round 1, 5-6 for the Round-1 losers, 7-8 for Winners Round 2, 9-10 for
the crossed drops, 11-12 for the Final Four and 13 for the bracket final - and the
numbers restart in each bracket, so a director can call matches straight off the
printed chart. The whole field is numbered as **one bracket**: a single grouping of 8
reads exactly like the printed sheet (1-13), and each grouping after it continues the
count instead of restarting, so a 16-entrant field runs 1-26 and no two boxes share a
number. The badge sits in the box's top-left corner and only appears for this format;
the Display window shows the same numbers and the same loser line. Each box whose
loser plays on also carries a helper line at its foot naming where that loser goes
("Loser to 17"), so the drop is visible before the match is played; a box with no such
line eliminates whoever loses it.

### Round Robin

No elimination at all — every entrant plays every other entrant exactly once. The
winner is simply whoever tops the standings once every match is played. Standings are
ranked by these rules, applied strictly in order — each one is used only to break a
tie the rule above it couldn't:

1. Wins (most wins first).
2. Among entrants tied on wins: head-to-head record against just the others they're
   tied with. Beating the person you're level with counts before any score margin.
3. Still tied: point differential — the "Diff" column: total games (racks) won minus
   total games lost across all matches. It rewards winning by bigger margins, so a 5–1
   record built on 7–2 wins outranks a 5–1 record built on 7–6 wins.
4. Still tied: games-won percentage (then player name, so the order is always
   deterministic).

Because the order is strict, a player can finish ahead of someone with a better Diff
and a higher games-won %: if the two are tied on wins and one beat the other
head-to-head, that head-to-head result settles it and the later measures are never
consulted.

### Ring Game

A money game, not a bracket — based on rotation 9-ball or 10-ball rules (you choose
which when setting up the tournament). Every player buys in (funding a shared pot)
and is drawn into a fixed shooting order. The current shooter keeps shooting until
they miss; pocketing the 5-ball pays out and keeps them at the table, pocketing the
9-ball (or 10-ball) pays out, ends the rack, and passes the break to the next player.
Any player can cash out at any point, locking in their net result. The session ends when
only one player is left, or immediately once the pot has been paid out to $0 — so a ring
game where all the buy-in money has been won finishes on its own, with no need to cash
players out one by one. A payout larger than the remaining pot is capped at what's left,
so the game can never pay out money it doesn't hold.

### Chip Tournament

A "lives" tournament, not a bracket. Every player buys in and starts with the same
number of chips. Players are shuffled into random order and seated two-per-table
at whatever tables are set up; extra players wait in a "Next Up" queue. Each
recorded game costs the loser a chip and removes them from that table — the
winner stays put, and the next player in the queue takes the loser's seat (or, if
the loser still has chips, they go to the back of the queue instead of leaving).
A player at zero chips is eliminated (their finishing place is locked in at that
moment). The last player still holding chips wins the tournament; see
[Section 6](#6-entry-fees-and-prize-payouts) for how payouts are configured, and
the standings grid for each player's chip count, games won, and win percentage.

## 8. The Display window

Click **Open Display Window** (on the Tournament tab) to open a second, read-only
window meant for a projector or a second monitor facing the room. It automatically
mirrors whatever's happening on the Tournament tab in real time — no manual refresh
needed:

- Tournament name and status.
- The **live round** for a Modified Single Elimination tournament (the Tournament tab shows
  the same panel, warning and sudden-death flags above its bracket): the printed stage the
  board is up to, with its official start, its sudden-death time and a live countdown
  (`h:mm:ss`). The round follows the tables rather than the sheet: a stage with a match
  being played is the round under way, even when an earlier stage still has matches
  waiting (a Winners Round 2 match can be started while the round-1 losers have not begun),
  and with nothing on a table the panel names the first stage with a match still to play.
  So it follows the matches as they are started and finished, with nothing to advance by
  hand. Until the published start
  arrives the panel reads **Waiting for start**, with that start underneath: the round
  hasn't begun, so its time limit isn't running and there is nothing to count down yet. When the countdown reaches
  zero the panel and the countdown turn red, and every match in that round that is still
  unfinished gets a **Sudden death** flag pinned above its box on the bracket, so the
  room can see which tables are playing under sudden death. In the last ten minutes before
  the deadline an amber **10-MINUTE WARNING** strip appears under the panel with the
  minutes remaining ("sudden death in 9:42"), giving the room time to finish; it disappears
  at zero, when the panel itself turns red. Hidden for the formats that have no round
  schedule, and once every stage has played out.
- A **PACE** line under that panel, once at least one match has been played: this event's
  own average match length (measured from the matches actually played — forfeits and matches
  stopped almost immediately are left out), how many matches are left across how many tables,
  and the time they project to finish. For a Modified Single Elimination round with a
  published start it also compares that projection with the round's sudden-death time and
  says how far past the limit the round lands ("running 15 min late", or "12 min inside the
  limit"), turning red when the round is projecting late. The estimated finish moves with the
  clock: time passing with nothing finishing pushes it later, which is the point. Before any
  match has been played there is no honest average to project from, so the line stays hidden.
- A "Now Playing" board showing which match is on which table. Each card carries the
  match's bracket number ("Match 12") above the players in Modified Single Elimination,
  so a match can be called by number and table together; formats with no numbered board
  just show the table and the players. A free table reads "Open".
- A **Next Up** list under that board: the matches that are ready to start (both players
  known, nothing played), in the order the board plays them - the printed match number on a
  Modified board, the bracket's own round order everywhere else. Each card names the
  players, the round, and the table when one is already picked
  ("Semifinals  ·  Table 3"), or **table to pick** until it has one, so the room can be
  called without reading the whole bracket. It shows six cards and then says how many more
  are waiting, and it is hidden for Ring Game and Chip Tournament, whose boards have their
  own Next Up queue.
- The live bracket (for elimination formats), Standings (Round Robin), rotation and
  money board (Ring Game), or table board, Next Up queue, and standings board (Chip
  Tournament) — completed matches' winners are highlighted. The bracket is the same
  one the Tournament tab draws, so in Modified Single Elimination every box carries the
  APA match number and, where its loser plays on, the same "Loser to 10" helper line.
  Later rounds are centred between the two boxes that feed them and joined to them by
  connector lines, and a pod's Final Four and Bracket Final continue those winners
  columns - level with the round their winners come from, and centred on it - rather
  than starting again at the top of the board. Winners progression is drawn solid and
  every loser's path (a drop into the consolation bracket, or a consolation winner's
  hand-off) dashed, so the two flows stay apart even when the board is fitted to the
  screen. Clicking a match traces it there as well: the match is ringed, the matches that fed
  it plus its winner's route and its loser's drop stay lit, and everything else fades back -
  click it again (or click the empty space between boxes) to show the whole board. Handy when
  someone in the room asks where a player came from.
- The **Prize Payouts** panel, if the tournament has payouts configured (see
  [Section 6](#6-entry-fees-and-prize-payouts)) — not shown for Ring Game.
- The **Final Results** column on the right, once the tournament completes — every
  entrant in finishing order plus any prize (see [Section 6](#6-entry-fees-and-prize-payouts)).
- A large, faded ball graphic fills the background of the whole window — an 8, 9,
  or 10 ball matching whichever game the tournament is set to (8-Ball, 9-Ball, or
  10-Ball).

When no tournament is selected — or the one being shown is deleted — the Display window
(and the Tournament tab) clears itself automatically: the bracket and the "Now Playing"
board disappear and the header reads **"No tournament selected"**, so a stale bracket is
never left on screen.

Click **Full Screen** (or press **F11**) to hide the window chrome and fill the whole
screen — ideal for projecting to the room. Press **Esc** or the button again (now
labelled **Exit Full Screen**) to return to a normal window.

For an elimination bracket **or** a Round Robin schedule, the Display window has its
own **Zoom** controls (**−** / **+** / **Reset** / **Fit**, or the mouse wheel over the
content) so you can size the whole bracket or the full set of round columns to whatever
screen or projector you're using — **Fit** scales it to fit the window. **Drag the empty
space between boxes** (or drag with the middle mouse button) to grab the bracket and move
it around once it's zoomed in past the edge of the screen. This only affects the Display
window's own view; it changes nothing on the Tournament tab. (These controls don't appear for Ring Game or Chip Tournament, which have no
scaled bracket/schedule.)

Nothing else in the Display window is clickable/editable — it's purely for the
audience to watch. All control of the tournament itself stays on the main Tournament tab.

## 9. Appearance

An **Appearance** picker sits in the app header (between the tab strip and the **Backups**
button, so it's reachable from every tab). It sets the colour scheme for the **whole app** —
every tab, every pop-up window (player/team editors, Help, About, Backups) and the Display
window, including their title bars — and repaints instantly with no restart, even with several
windows already open.

The choices are:

- **Match Windows** (the default) — follows your Windows light/dark mode setting, and keeps
  following it live if you change it in Windows while the app is open.
- **Light** — always the light scheme, whatever Windows is set to.
- **Dark** — always the dark scheme, whatever Windows is set to.
- **Slate** — a cooler blue-grey dark scheme, for rooms where the neutral dark reads too
  stark or the projector washes it out.

Five more schemes are named after the organisations whose colours they borrow from (the app is
not affiliated with any of them — these are just colour schemes):

- **APA League** — light, in the American Poolplayers Association's blues (`#0063A8` on pale
  blue-white), for league nights that run on the APA's red-white-and-blue look.
- **USA Pool League** — deep navy surfaces with the USA Pool League's red as the accent, the
  stars-and-stripes pairing its branding leans on, as a dark scheme.
- **BCA Classic** — strictly black and white after the Billiard Congress of America's mark: no
  hue at all, with white as the highlight colour.
- **Nineball Tour** — near-black with the 9-ball's yellow, after the World Nineball Tour's
  broadcast graphics.
- **TAP League** — light, in the crimson and navy of the TAP Pool League's wordmark (`#D51633`
  on white pages, with the navy as the second accent).

Your choice is remembered, so the app opens in the same scheme next time. It's stored in
`%LOCALAPPDATA%\PoolTournamentManager\appearance.txt` beside the database — delete that file
to go back to **Match Windows**. Changing the scheme never touches your tournament data —
playing matches, the Display window, backups and help all behave identically in every scheme.

## 10. Your data, backups and restoring

Players, teams and tournaments live in a single SQLite database in
`%LOCALAPPDATA%\PoolTournamentManager` (`tournaments.db`), not next to the exe, so
upgrading or reinstalling the app never touches your data.

**One copy at a time.** The app runs a single copy: if it is already running, launching it
again brings the running window to the front and the new copy closes itself. The second
copy stops before it touches the database — it doesn't take a backup or run an upgrade step — so
two windows can never write the same `tournaments.db` at once, which is the one way a
pick or a result could be silently lost.

**Automatic backups.** A timestamped copy of the database is saved to a `backups` folder
beside it each time the app starts, *before* any upgrade step runs, so a bad upgrade can
never take the season's data. While the app is open it keeps taking copies too - every ten
minutes, and one when you close it - so a crash, a power cut or a Windows restart costs the
last few minutes of results rather than the whole day. The twelve most recent copies are
kept and older ones are deleted automatically, so the folder can't grow without limit. The
first start on a new version is different: its copy is named after the version that is
opening the data, for example `tournaments-20261217-093000-before-0.97.db`, and that rotation
never deletes it. It stays until you delete it yourself, so the state from before the
upgrade can be restored after any amount of later play.
Every copy is taken with SQLite's online backup, which includes results still sitting in the
write-ahead log — a plain file copy can miss those.

**After a crash or a power cut.** The app keeps a small marker file while it runs and removes it
when it closes normally. If the marker is still there at the next start, the last run was cut
short, and a note appears above the tabs: when that run started, every match the record still
shows as playing (with its score and table), a ring game's rack and shooter, or a chip event's
remaining players, and what to check. The note names the scores to compare with your paper sheet,
any money ticks that were saved, and **Check data…** for anything the early end left behind. It
changes nothing by itself. **Close** hides it until the app is opened again.

**The Backups window.** Click **Backups** in the app header (next to **About**, so it is
reachable from every tab):

- **Back up now** — take an extra copy immediately, e.g. before a risky re-draw or a
  large roster change.
- **Restore selected…** — replace your current data with the highlighted copy. The app
  asks for confirmation, saves the data it is about to replace as another backup, then
  closes; reopen the app to use the restored data. A file that isn't an intact Pool
  Tournament Manager backup is refused rather than copied over your database.
- **Open backup folder** — shows the copies in File Explorer so you can move one to
  another drive or memory stick.
- **Test this copy** — open the highlighted file read-only and count its rows: tournaments,
  players, teams and matches. A copy that is damaged, is not one of this app's backups, or has
  gone missing is reported in the status line, and your current data is not touched. A table the
  copy predates counts as none, so an old file still tests clean.
- **Save a copy elsewhere…** — write the highlighted copy into another folder: a memory stick, a
  second drive, or a folder that a cloud app syncs. The copy is checked straight away (it is
  opened and its rows are counted), and the status line names the file. A file of the same name
  in that folder is never replaced; the new copy takes the next free name. If the folder is on
  the same drive as your data, the status line says so, because a disk failure still takes both
  copies.

Because the data being replaced is saved first, a restore made by mistake can be undone
by restoring the newest backup the restore itself created.
