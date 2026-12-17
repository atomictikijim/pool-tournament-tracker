using System.Collections.Generic;

namespace PoolTournamentManager.App.Help;

/// <summary>Identifies which tab a help request came from, so <see cref="HelpContentProvider"/>
/// can return the matching contextual guide.</summary>
public enum HelpTopic
{
    Players,
    Teams,
    Tournament,
    TournamentSettings,
}

/// <summary>The kind of a single block of help text, used by HelpWindow's item template to style
/// it (heading vs. paragraph vs. bullet). Keeps the content itself free of any presentation markup.</summary>
public enum HelpBlockKind
{
    Heading,
    Subheading,
    Paragraph,
    Bullet,
    SubBullet,
}

/// <summary>One styled line/paragraph of a help document.</summary>
public sealed record HelpBlock(HelpBlockKind Kind, string Text);

/// <summary>A whole tab's contextual help: a window title plus the ordered blocks to render.</summary>
public sealed record HelpDocument(string Title, IReadOnlyList<HelpBlock> Blocks);

/// <summary>
/// Supplies the contextual help shown by the "?" button on each tab. The content mirrors the
/// end-user manual in FUNCTIONS.md at the solution root - if the app's user-visible behavior
/// changes, update both together (see CLAUDE.md's documentation policy).
/// </summary>
public static class HelpContentProvider
{
    public static HelpDocument For(HelpTopic topic) => topic switch
    {
        HelpTopic.Players => Players(),
        HelpTopic.Teams => Teams(),
        HelpTopic.Tournament => Tournament(),
        HelpTopic.TournamentSettings => TournamentSettings(),
        _ => new HelpDocument("Help", new List<HelpBlock>()),
    };

    private static HelpDocument Players() => new("Players Tab — Help", new Builder()
        .H("Players")
        .P("The Players tab holds your persistent roster of individual players. Anyone you add here is saved automatically and can be reused across any number of tournaments. The grid lists every player; the toolbar above it has New Player, Edit and Delete. Creating and editing both happen in a small pop-up window, so the grid always shows your saved roster.")
        .Sub("Adding a player")
        .B("Click New Player to open the editor window.")
        .B("Fill in First Name and Last Name (required). Email and Phone are optional.")
        .B("Optionally enter one or more ratings — Fargo, TAP, APA 8-Ball skill (1–9) and APA 9-Ball skill (1–9). These are only used if you later choose to seed a tournament by rating, so leave any you don't track blank.")
        .B("Click Save. If something required is missing or a rating is out of range, the window stays open and shows the problem in red. Cancel discards your changes.")
        .Sub("Editing a player")
        .P("Select a row and click Edit — or just double-click the row. The same window opens pre-filled; change any field and click Save.")
        .Sub("Deleting players")
        .P("Select one or more rows (hold Ctrl to pick several, or Shift to select a range) and click Delete. You'll always be asked to confirm first, since deletion can't be undone. A player currently entered in a tournament can't be deleted — the status line at the bottom names anyone skipped for that reason.")
        .Sub("Merging duplicate rows")
        .P("If the same person is in the roster twice, use Merge… instead of Delete. Select the row that should go, click Merge…, pick the rows to keep and to merge away, and read the summary before you click Merge.")
        .B("Every tournament entry of the removed row moves to the kept row, so the season history, standings and head-to-head lines are joined on one player. Scores, tables and results do not change - a match keeps its entrant, and the entrant keeps its place.")
        .B("A blank Fargo, TAP or APA rating on the kept row is filled from the removed row. A rating the kept row already has stays as it is, so a merge never changes a rating you chose.")
        .B("The removed row is deleted. If one event already holds both rows, that event keeps both and the status line names it, because one event cannot have one person in against themselves.")
        .Sub("Season history")
        .P("Select a player and the panel beside the grid shows their season: the matches they won and lost, their win rate, their place in the standings and how many of the events they entered they actually played in. Below that are the full season standings and a head-to-head line against every opponent, across all your events — archived ones included.")
        .B("A match counts once it is completed with two players. A bye does not count; a forfeit counts as the win or loss the bracket gave it.")
        .B("An event counts as played in once the player has a match on a table there, so a roster spot for next week is an entry, not an attendance. A player with no completed match yet is not ranked.")
        .B("The panel re-reads when you select a player and when you return to this tab, so a result finished on the Tournament tab appears without a restart. It only reads - nothing here can change a result.")
        .Build());

    private static HelpDocument Teams() => new("Teams Tab — Help", new Builder()
        .H("Teams")
        .P("The Teams tab works exactly like the Players tab, with its own New Team, Edit and Delete toolbar and the same pop-up editor. A team is just a name plus two optional descriptive fields, and is used as an entrant in the formats that support team play.")
        .Sub("Adding a team")
        .B("Click New Team to open the editor.")
        .B("Enter the Team Name (required).")
        .B("Optionally fill in Division (a short code such as \"1\" or \"A\") and Location (the pool hall the team plays out of). Neither affects scheduling or seeding — they're informational, shown in the grid so you can tell similarly-named teams apart.")
        .B("Click Save (or Cancel to discard).")
        .Sub("Editing and deleting")
        .P("Edit (or double-click) a selected row to change it, and Delete selected rows after confirming — exactly as on the Players tab. A team that is entered in a tournament can't be deleted.")
        .Sub("Where teams are used")
        .P("Teams can only be entrants in Single, Double and Modified Single Elimination — tick Use Teams on the Tournament Settings tab. Round Robin, Ring Game and Chip Tournament are players-only.")
        .Build());

    private static HelpDocument TournamentSettings() => new("Tournament Settings Tab — Help", new Builder()
        .H("Tournament Settings")
        .P("This tab is where you create and configure a new tournament. Fill in the form on the left, choose entrants in the middle, then click Create Tournament — the app switches to the Tournament tab and opens your new event automatically.")
        .Sub("The form")
        .B("Name — whatever you want to call the event.")
        .B("Event date — the day the event is actually played, defaulting to today, typed in your own date format (e.g. 12/8/2026). Exports print this date rather than the day the tournament was set up. Leave it empty if the date isn't settled yet; exports then say the date wasn't recorded. A running or finished event's date can still be corrected from the Tournament tab (the Event date box beside Export...), which saves only the date and never rebuilds the bracket.")
        .B("Game — 8-Ball, 9-Ball or 10-Ball. This is a label only; it doesn't change any scoring or bracket logic.")
        .B("Format — Single Elimination, Double Elimination, Modified Single Elimination, Round Robin, Ring Game or Chip Tournament (see Formats, below).")
        .B("Use Teams — appears for the three elimination formats; tick it to enter Teams instead of individual Players.")
        .B("Seed by rating — appears for Single/Double Elimination and Round Robin when using Players; choose which rating to seed entrants by. Players with no rating on file are seeded last.")
        .B("Number of tables — required for every format except Ring Game. Matches can't be started until the tournament has this many tables (you can add more later from the Tournament tab).")
        .B("Format-specific fields appear automatically: Ring Game asks for the game type (9-ball or 10-ball), buy-in and 5-ball/9/10-ball payouts; Chip Tournament asks for starting chips per player, plus an optional skill-rating grid that gives stronger players fewer chips.")
        .B("Entrants — tick everyone who's playing. Click Refresh if you just added someone on another tab. The Filter panel on the right narrows a long roster without ever unchecking anyone already selected.")
        .Sub("Entrant count requirements")
        .B("Double Elimination accepts any count of 2 or more. Its bracket always runs at the largest power of two that fits (2, 4, 8, 16, 32…) - it's never padded with byes - and the lowest seeds beyond that size wait on a waitlist until enough more entrants join to fill the next power of two. Waitlisted entrants don't play or pay an entry fee until they're admitted.")
        .B("Modified Single Elimination needs entrants that split into brackets of 6-8: 6-8 for one bracket, 12-16 for two, 18-24 for three, 25-32 for four, and so on - every bracket must hold at least 6. Counts of 9, 10, 11 and 17 aren't allowed.")
        .B("Single Elimination, Round Robin, Ring Game and Chip Tournament accept any count of 2 or more.")
        .P("If you pick an unsupported count, the app tells you exactly what's required instead of creating a broken bracket.")
        .Sub("Entry fees and prize payouts")
        .P("Every format except Ring Game and Modified Single Elimination can charge an entry fee and pay out a prize pool by finishing place (Ring Game has its own buy-in and money-ball payouts; Modified Single Elimination is a no-prize qualifier):")
        .B("Entry fee ($) — what each entrant pays. A live total shows the fee times the number of entrants currently checked.")
        .B("Tournament host fee (%) — the cut the organizer keeps before anything is paid out. Leave at 0 if the whole entry fee goes to prizes.")
        .B("Number of payout places — how many finishing places get paid (e.g. 3 for 1st/2nd/3rd). Leave at 0 for no prizes.")
        .B("Place N: % — each place's share of the prize pool (entry fees minus the host cut). The percentages across all places must add up to exactly 100% before the tournament can be created.")
        .B("Prizes are paid in whole dollars. Each place's share is worked out in dollars and any dollar left over from rounding goes to the highest places, so the payouts add up to the prize pool exactly; leftover cents after the host cut stay with the host.")
        .B("Once the event has started, change these three values with Money... on the Tournament tab. It writes only the fee, the host cut and the places, so the field, the bracket and every result stay as they are. The same window lists the places with a Paid tick: tick it when a place's prize has been handed over, and the warning names that place before you save. Taking a tick back keeps the record - the amount, the day and time it was paid and when the tick was cleared - so a mis-click cannot erase a hand-out. The time shows with the day, so two prizes paid in one evening read apart. When a fee change makes a place worth a different amount than the one on record, the row shows both, e.g. \"recorded $24, now $30\". A Still to pay line under the list adds up the places not ticked and the entry fees still short, so the pay table has its number at the end of the night. A tick is saved at once, so the Cancel button reads Close after the first one, and a line under the list says the ticks are kept - only the fee, the host cut and the places wait for Save money. Every box has an access key - Alt+E for the entry fee, Alt+O for the host fee, Alt+P for the payout places and Alt+S for Save money; Esc cancels or closes - and a screen reader names each Paid tick and each place box with its place, the person and the amount.")
        .Sub("Editing an existing tournament")
        .P("While a tournament is still Not Started you can reopen it here using the Edit Tournament button on the Tournament tab; every field pre-fills from its current settings and Create Tournament becomes Save Settings. Saving rebuilds the bracket from scratch but keeps it as the same tournament.")
        .Sub("The formats")
        .B("Single Elimination — classic knockout; lose once and you're out. Seeded so the strongest players meet as late as possible; non-power-of-2 fields give byes to the top seeds.")
        .B("Double Elimination — losing once drops you to a Losers bracket instead of eliminating you. The Winners- and Losers-bracket champions meet in a Grand Final, with a possible bracket-reset rematch if the Losers-bracket champion wins it. A field that isn't a power of two plays the largest power of two that fits; the extra (lowest-seeded) entrants wait until the field grows to the next size.")
        .B("Modified Single Elimination — APA's qualifier format; everyone is guaranteed at least two matches. Entrants split into independent brackets of 6-8, and each bracket crowns one qualified winner, so a field of 16 produces two, 24 produces three and 32 produces four. Inside a bracket the wiring follows the APA's printed board: round-1 losers play each other in the consolation column, and the round-2 losers drop into the opposite half's consolation match (crossed), so you never replay your first-round opponent straight away. Brackets never cross - entrants stay in the bracket they were drawn into. Each box on the bracket is tagged with the match number the APA prints in that slot (matches 1-4 are round 1, 5-6 the round-1 losers, 7-8 round 2, 9-10 the crossed drops, 11-12 the Final Four and 13 the bracket final), so you can score straight off the printed chart. Each box also names where its loser plays next (\"Loser to 10\"), and a box with no such line eliminates whoever loses it. A field with more than one grouping is numbered as one bracket - the next grouping continues the count (14-26 for 16 entrants) instead of restarting at 1 - so every box has its own number. Winners are shown as \"Qualified\" in the Final Results; there is no prize pool for this format.")
        .B("Round Robin — no elimination; everyone plays everyone once. Standings rank by wins, then head-to-head, then point differential, then games-won %.")
        .B("Ring Game — a rotation 9-ball or 10-ball money game (not a bracket, you choose the game type): players buy in, shoot in a fixed order, and cash out individually.")
        .B("Chip Tournament — a lives game: every player starts with a chip count (the same for everyone unless you assign starting chips by skill rating), loses one per loss, and is eliminated at zero. The last player standing wins.")
        .Build());

    private static HelpDocument Tournament() => new("Tournament Tab — Help", new Builder()
        .H("Tournament")
        .P("This tab is where you run a tournament once it has been created. The left column lists every tournament you've made — click one to select and operate it on the right. (You create new tournaments on the Tournament Settings tab.) Use the Status drop-down above the list to show only Not Started, In Progress or Completed events, or Archived to see the tournaments you've put away.")
        .Sub("Status: Not Started, In Progress, Completed")
        .P("Elimination and Round Robin tournaments start out Not Started — the bracket already exists so you can review the matchups, but nothing is locked in. They become In Progress the instant you Start the first match, and Completed once the champion is decided. Ring Game and Chip Tournament skip straight to In Progress.")
        .Sub("Before play begins (Not Started only)")
        .B("Reshuffle Bracket re-draws the bracket from a completely random shuffle of the same entrants — it always ignores rating seeding. Reshuffle as often as you like until the first match starts.")
        .B("Edit Tournament reopens the tournament's settings on the Tournament Settings tab.")
        .B("An Add Player / Add Team picker lets you add an entrant, which regenerates the bracket. All three of these disappear once the first match starts.")
        .Sub("Archiving, restoring and deleting a tournament")
        .P("Archive is the recoverable way to put a tournament away: it hides it from the list and takes it off the board, but keeps the tournament and every result exactly as it was - nothing is copied, rebuilt or deleted. Set the Status drop-down to Archived to find it again; selecting it there loads it back onto the board for viewing or exporting, and Restore puts it straight back into the normal list unchanged. Use it for a mis-click on the wrong row, or for a finished event you still want on file.")
        .P("Delete Tournament permanently removes the selected tournament with its bracket, matches, tables and entrant list, after a confirmation. The players and teams themselves stay on their rosters for other tournaments. Deletion can't be undone, so archive instead if you only want it out of the way.")
        .Sub("Locking a finished tournament")
        .P("Once an event is completed and its results are final, click Lock (with a confirmation). A locked tournament refuses every change - results, scores, the event date, tables, entry fees, published round starts and the Ring Game and Chip Tournament buttons - and the status line says why. The list shows Completed · Locked, a banner under the event date says the record is read-only, and finished matches no longer offer Reopen.")
        .B("Only a Completed tournament can be locked, so a board still being played cannot be frozen by mistake. The lock is saved with the tournament and survives a restart.")
        .B("To make a correction, click Unlock (also confirmed), fix the result, then lock it again. Archiving, restoring and exporting are not edits, so a locked tournament still does all three.")
        .Sub("Duplicating for next week")
        .P("Duplicate makes a new tournament out of the selected one: the game and format, the tables, the entry fee, host fee and payout places, the sudden-death limit and the whole roster come across, along with a Ring Game's buy-ins or a Chip Tournament's chips and skill ranges, and a fresh bracket or schedule is drawn. Nothing played is copied - no matches, scores, results, entry money or published round starts - so the copy starts Not Started. It is named with \"(copy)\" on the end and opens on the board; use Edit Tournament to rename or adjust it.")
        .Sub("Tables")
        .P("The Tables count shows how many tables you've added. Add Table adds another on the fly. A table you pick for a match is saved the moment you pick it — there's no separate save step, and the pick survives reselecting the tournament or closing the app. Clear beside the picker takes a pick back before the match starts, which hands the table to every other match again.")
        .Sub("Playing a bracket or Round Robin")
        .B("In a match box, pick a table from the dropdown (only tables no other unfinished match holds are listed — in play, or already picked for another match) and click Start. You can't start a match without picking a table, and Start refuses a table another unfinished match already holds even if that match hasn't begun — the status line names the match holding it, so clear that pick or give this match another table.")
        .B("While in progress the box shows the table it is running on as a picker, a live mm:ss timer and a Finish button, so you can call the match out by its number and table together. Choosing another table there moves the match — the clock and start time are untouched and the old table goes back into the other boxes' pickers.")
        .B("The round table sheet above the board lists the round being played as one working list: every match still to play in match order (M1, M2...), each with its table picker and Start, plus a strip of every table marked free, picked or live. A whole round can be assigned and started from there, and the sheet moves on to the next round as the matches finish - a pick or a Start on it is the same pick and Start as on the match's box. Assign tables gives every match still to start a free table in one action, in match order, saving the whole batch at once: a pick already made keeps its table, and if the free tables run out the remaining matches keep waiting (the status line says how many) until you clear a pick or a table comes free.")
        .B("Enter both scores, then click Finish. The winner is highlighted and advances automatically, and the box shows the final match duration.")
        .B("A score that can't be a result is refused before it is recorded - a tie (\"A match cannot end in a tie; one player must win.\") and a negative number. A score far above the game's usual range, say 51 in an 8-Ball race, is questioned first, so a stray digit can't quietly decide the match; decline and the match stays in progress as it was.")
        .B("To fix a score that was entered wrong, click Reopen in the finished match's box. It goes back in play with its scores kept (change the wrong number, then Finish again); while it's open the box shows the duration it was recorded with (\"Recorded 04:12\") rather than a running timer, so correcting a score never changes how long the match is recorded as taking. Reopening on its own leaves every later match exactly as it was played. If the corrected score keeps the same winner (a typo in the losing score), nothing downstream moves and the tournament goes straight back to Completed; only if the other player now wins are the later matches that depended on the old result cleared - transitively up the bracket and through the losers bracket - because their results are no longer trustworthy. Those matches are re-created as the corrected score works forward again, and the status line tells you how many were cleared. If one of them is actually in progress on a table right now, you're asked first (\"Correct a finished match?\", naming the match and its table) - cancel and nothing changes; go ahead and only a changed winner stops it: its table is freed, the status line reports it so it's clear it has to be started again, and it comes back as a fresh Scheduled match. The bracket, Round Robin standings, Final Results and prize payouts all recompute from the corrected result.")
        .B("Round Robin shows round columns plus a live Standings panel instead of a bracket tree; Start/Finish and score entry work the same.")
        .B("For a large bracket or a Round Robin schedule, use the Zoom controls (or scroll the mouse wheel over it, which zooms about the pointer); Fit sizes the whole thing to the screen. Drag the empty space between boxes - or drag with the middle button - to grab it and move it around, in either view.")
        .B("A Double Elimination field that isn't a power of two shows a Waitlist panel listing who's waiting. Add entrants (before the first match starts) until the field reaches the next power of two; the whole bracket is then regenerated at that size and the waitlisted players join it.")
        .Sub("Withdrawing an entrant")
        .P("When an entrant leaves - a no-show, or a walkout mid-event - open Entries & entry fees above the bracket and click Withdraw on their row. You don't need to invent a score: every match they had left is recorded as a forfeit to their opponent, who advances exactly as though they had won, and the box says \"Forfeit - no score\". The entrant keeps their place in the field and their entry fee, so the standings and Final Results stay true.")
        .B("In Double Elimination a withdrawal can reach two matches: losing the walkover drops them into the losers bracket, and that match is forfeited too. A match that only appears later, once an opponent's other result comes in, is settled the same way.")
        .B("In Round Robin every match they had left is forfeited at once. A match involving a withdrawn entrant can't be started.")
        .B("Reinstate puts a mistakenly withdrawn entrant back in the field; matches already recorded as forfeits stay recorded, so reopen one with its Reopen button to put it back on the board.")
        .B("Withdrawing is refused once the tournament is complete - reopen the deciding match first.")
        .Sub("Entry fees collected")
        .P("The entry fee is what the tournament charges; the Entries & entry fees panel records what has actually been taken. The Fee column shows each entrant's fee, the Paid tick records that it is in hand (saved the moment it is ticked), and the header reads e.g. \"$360 of $400 collected · 4 unpaid\".")
        .B("The Prize Payouts summary follows: \"Entry fees $400 · $360 collected ($40 outstanding) · ...\". The pool is still budgeted from the published fee times the field, so an unpaid or comped entrant shows as money still to come rather than shrinking the prizes on screen.")
        .B("Waitlisted Double Elimination entrants are left out - they aren't playing, so their fee isn't part of this event's pot.")
        .B("A tournament with no entry fee has nothing to tick; the panel just shows the field size.")
        .B("To change the fee, the host's cut or the paid places at any time - running or finished - use Money... beside Edit Tournament. It never rebuilds the bracket. The window also records which places have been paid: tick a place there when its prize has been handed over, it saves at once, and the warning names those places before a change is saved. A settled row reads \"(paid)\" here and on the Display window. Unticking a place keeps the record and marks it taken back, so the amount, the date and the time stay on the person. When a fee change makes a place worth a different amount than the one on record, the row shows both, e.g. \"recorded $24, now $30\". A Still to pay line under the paid list names every place not ticked and the entry fees still short, e.g. \"Still to pay: 2nd place ($12) and $30 in entry fees from 3 entrants - $42 in all\", and hides while nothing is owed. Because a tick is saved at once, the Cancel button reads Close once a place has been ticked, and a line under the list says the ticks are kept.")
        .Sub("Exporting and printing")
        .P("Export..., at the bottom of the left column, writes the tournament out for the printer or a spreadsheet. Tick Final results (each place and prize), Payouts (each place that pays, what it pays, what was recorded as paid and the day and time - print it and keep it for the night's records), Standings (Round Robin, Ring Game and Chip Tournament only - an elimination bracket's finishing order is its Final Results) and Round table sheet (the round being played, match by match, with each match's table). Table history adds what each table did: the matches it ran, its average match length in minutes, and how many of its matches had their result reopened to correct it - the only lasting record of a disputed result, since reopening keeps the score and the times. It appears once a match has been played on a table, and lists a table that has run nothing with a blank average. A section the tournament doesn't have is greyed out with the reason.")
        .B("Web page (printable) writes one .html page with every ticked section, opens it in your browser when it finishes, and prints with Ctrl+P.")
        .B("CSV (spreadsheet) writes one .csv file per ticked section beside the name you choose - ...-final-results.csv, ...-payouts.csv, ...-standings.csv, ...-round-sheet.csv - ready for Excel.")
        .B("The exports carry the tournament's event date (set on the Tournament Settings tab), not its creation date; if no date is recorded the page says so. The Event date box beside Export... sets or corrects that date at any point - including while the tournament is running or after it has finished - and saves only the date, so the bracket is never rebuilt.")
        .Sub("How Round Robin standings are decided")
        .P("Round Robin has no elimination — the winner is simply whoever tops the standings after everyone has played everyone once. The order is decided by applying these rules in sequence, each one used only to break a tie the rule above it couldn't separate:")
        .B("Match wins — most wins first.")
        .B("Head-to-head — among players tied on wins, whoever won the match(es) played between just those tied players ranks higher. Beating the person you're level with is treated as more meaningful than your scores against everyone else.")
        .B("Point differential — the \"Diff\" column: total games (racks) won minus total games lost across all your matches. It rewards winning by bigger margins, so a 5–1 record built on 7–2 wins outranks a 5–1 record built on 7–6 wins.")
        .B("Games-won % — games won out of all games played, as a final numeric tiebreak (then player name, purely so the order is always deterministic).")
        .P("Because the rules are applied strictly in that order, a player can finish ahead of someone who has a better Diff and a higher games-won %: if the two are tied on match wins and one beat the other head-to-head, that head-to-head result settles it and the later measures are never even looked at.")
        .Sub("Running a Ring Game")
        .B("Made the 5 — the current shooter pockets the 5-ball, is paid the 5-ball payout, and keeps shooting.")
        .B("Made the 9/10 (rack over) — the current shooter pockets the 9-ball (in 9-ball games) or the 10-ball (in 10-ball games), is paid, the rack ends, and the break passes to the next player.")
        .B("Miss / Next Player — the turn passes to the next active player with no payout.")
        .B("Cash Out (on a player's card) — that player leaves the game and their net is locked in. A live Ledger tracks every player's buy-in, winnings and net.")
        .B("A money-ball payout can never exceed what's left in the pot: if the pot holds less than the configured payout, the shooter is paid the remainder instead and the status line says the payout was capped.")
        .B("The session ends when one player remains, or as soon as the pot has been paid out to $0 - so a game where all the buy-in money has been won finishes on its own.")
        .Sub("Running a Chip Tournament")
        .B("Click Shuffle & Seat Players once before the first game to randomly seat players two-per-table; extras wait in the Next Up queue. You can re-shuffle until the first game is recorded.")
        .B("When a player wins their table, click Wins next to their name. The loser drops one chip and — if they still have chips — goes to the back of the queue; at zero chips they're eliminated and their finishing place is locked in.")
        .B("The Next Up list shows who's waiting; the standings grid shows finishing place, chip count, games won and win %. The last player holding chips wins.")
        .B("While the tournament is running, each standings row also has − and + buttons in an Adjust column: use them to take a chip away as a penalty or add one as a bought chip. A player can't go below zero, and adding a chip to someone just eliminated brings them back into play.")
        .Sub("Prize Payouts")
        .P("If payouts are configured, a Prize Payouts panel shows the entry-fee, host-cut and prize-pool totals plus each place's payout. Round Robin and Chip Tournament update live; elimination formats show payouts once complete, grouping ties (e.g. \"3rd–4th (tied)\") and splitting their combined payout as evenly as possible in whole dollars, with any extra dollars going to the earlier names.")
        .Sub("Final Results")
        .P("Once a tournament completes, a Final Results column appears on the right (and on the Display window), listing every entrant in finishing order along with any prize their place earned. It shows for all placement formats even when no prizes are configured — the prize column is simply blank then. Tied bracket places are shown as a range (e.g. \"3rd-4th\"). For Round Robin and Chip Tournament this order is exact; for elimination brackets the champion and runner-up are exact and lower places are ordered by win/loss record. It replaces the Prize Payouts panel at completion so the same information isn't shown twice.")
        .Sub("Display window")
        .P("Open Display Window opens a read-only, projector-friendly second window that mirrors the live bracket/standings/board, prize payouts and final results in real time, over a faded ball graphic matching the game. It draws the same bracket this tab does, so in Modified Single Elimination the APA match numbers and the \"Loser to ...\" line under a box are on the projector too. Everything on it is purely for the audience to watch — all control stays on this tab.")
        .B("A Next Up strip under the Now Playing board lists the matches that are ready to start, in the order the board plays them (the printed match number on a modified board): the players, the round and the table if one is already picked, so the room can be called without reading the whole bracket. It shows up to six cards and says how many more are waiting; Ring Game and Chip Tournament keep their own Next Up queue instead.")
        .B("Full Screen (or press F11) hides the window chrome and fills the whole screen for projecting to the room; press Esc or the button again to return to a normal window.")
        .B("Once a match has been played to a finish, a PACE line under the live panel projects the finish from this tournament's own average match length: how many matches are left, across how many tables, and the time they project to. For a round with a published start it also says how far past that round's sudden-death time the round is projecting (\"running 15 min late\"), in red when it is running late. Before any match has been played the line stays hidden, because there is no honest average to project from.")
        .Sub("Your data and backups")
        .P("Players, teams and tournaments are stored in a database in your Windows AppData folder, not next to the app, so upgrading or reinstalling never touches them. The Backups button in the app header (next to About) shows the copies the app keeps and lets you restore one. The app runs one copy at a time: opening it again brings the running window forward instead of starting a second copy, so two windows can never write the same database.")
        .B("A copy is saved automatically before any upgrade touches your data when the app starts, again every ten minutes while it is open, and one more as it closes - so a crash costs the last few minutes of results, not the day. The twelve most recent copies are kept. The first start on a new version names its copy after that version (for example ...-before-0.97.db) and keeps it out of that clean-up, so the data from before the upgrade stays restorable.")
        .B("Back up now takes an extra copy on demand (e.g. before a risky change), and Open backup folder shows the files so you can copy one to another drive.")
        .B("Test this copy opens the chosen file read-only and counts its rows - tournaments, players, teams and matches - so a copy that cannot be read is found now, not when you need it. Your current data is not touched.")
        .B("Save a copy elsewhere… writes the chosen copy into another folder - a memory stick, a second drive or a synced folder - and checks it at once. A copy on the same disk as your data does not survive a disk failure, and the status line says so when the folder you pick is on that disk.")
        .B("Restore selected… replaces your current players and tournaments with the chosen copy. The app saves the data it is replacing first, then closes so the restored data can be loaded - reopen it to continue.")
        .B("After a crash or a power cut, a note above the tabs says when the last run started and what the record still shows as playing - each match with its score and table, a ring game's rack and shooter, or a chip event's remaining players - plus what to check. It changes nothing by itself; Close hides it.")
        .B("Check data… (under Backups) lists old leftovers in your tournaments and offers the obvious repair. A repair saves its own copy of the database first and shows the file, so a repair you did not want is undone with Restore selected… without losing the play since the app started. That copy is kept until you close the app, so the twelve-copy clean-up cannot take it during a long evening.")
        .Sub("Appearance")
        .P("The Appearance picker in the app header (next to Backups, reachable from every tab) sets the colour scheme for the whole app — every window, every dialog, and the Display window — and repaints instantly without a restart.")
        .B("Match Windows follows your Windows light/dark setting and keeps following it live; this is the default.")
        .B("Light, Dark and Slate pin that scheme regardless of what Windows is set to. Slate is a cooler blue-grey dark scheme for a dimmer room.")
        .B("APA League (pale blue and blue), USA Pool League (navy and red), BCA Classic (black and white, no colour at all), Nineball Tour (near-black with the 9-ball's yellow) and TAP League (white pages with the TAP wordmark's crimson and navy) are colour schemes inspired by those leagues' branding — purely cosmetic, the app isn't affiliated with any of them.")
        .B("Your choice is remembered for next time.")
        .Build());

    /// <summary>Tiny fluent helper so each document above reads as an ordered outline rather than a
    /// wall of <c>new HelpBlock(...)</c> calls.</summary>
    private sealed class Builder
    {
        private readonly List<HelpBlock> _blocks = new();

        public Builder H(string text) => Add(HelpBlockKind.Heading, text);
        public Builder Sub(string text) => Add(HelpBlockKind.Subheading, text);
        public Builder P(string text) => Add(HelpBlockKind.Paragraph, text);
        public Builder B(string text) => Add(HelpBlockKind.Bullet, text);
        public Builder SB(string text) => Add(HelpBlockKind.SubBullet, text);

        private Builder Add(HelpBlockKind kind, string text)
        {
            _blocks.Add(new HelpBlock(kind, text));
            return this;
        }

        public IReadOnlyList<HelpBlock> Build() => _blocks;
    }
}
