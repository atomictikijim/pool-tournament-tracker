using System.Globalization;
using System.Text;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.Core.Services;

/// <summary>
/// One titled block of an export: the section heading and its table. Cells are already formatted
/// strings, so the CSV and the HTML writer both take the same table and neither has to know how a
/// place range, a prize or a win percentage is spelled.
/// </summary>
public sealed class ExportTable
{
    public ExportTable(
        string title,
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string>> rows)
    {
        Title = title;
        Headers = headers;
        Rows = rows;
    }

    /// <summary>The section heading ("Final results", "Standings", "Round table sheet - Semifinals").</summary>
    public string Title { get; }

    public IReadOnlyList<string> Headers { get; }

    public IReadOnlyList<IReadOnlyList<string>> Rows { get; }
}

/// <summary>The whole exported page: what it is about, when, and its tables in the order chosen.</summary>
public sealed class TournamentExportDocument
{
    public required string Title { get; init; }

    /// <summary>"Double Elimination · 8-Ball · 4 entrants" - the line under the title.</summary>
    public required string Subtitle { get; init; }

    /// <summary>"Event date: 8 December 2026", or a note that it was never recorded.</summary>
    public required string DateLine { get; init; }

    public required IReadOnlyList<ExportTable> Tables { get; init; }

    public required DateTime ExportedAtLocal { get; init; }
}

/// <summary>
/// Builds a tournament's printable and spreadsheet output - the final results, the standings and the
/// round table sheet - and writes it as either a CSV table or one self-contained HTML page.
///
/// The data itself is never recomputed here: final results come from
/// <see cref="PrizePayoutService.ComputeFinalResults"/> and standings from the per-format standings
/// services, the same calls the tab's panels use, so an export can't disagree with the screen. The
/// round sheet is assembled by the app (its rows are the tab's own sheet rows) and handed in as an
/// <see cref="ExportTable"/>. Nothing here touches WPF, so the formatting is unit-testable.
/// </summary>
public static class TournamentExportService
{
    /// <summary>Every entrant's finishing place and prize, in place order. Null when the format has
    /// no finishing order yet - an elimination bracket that hasn't completed (its places only exist
    /// once the deciding match is in), or a tournament with no entrants at all.</summary>
    public static ExportTable? FinalResults(Tournament tournament)
    {
        var rows = PrizePayoutService.ComputeFinalResults(tournament);
        if (rows.Count == 0)
        {
            return null;
        }

        // Modified Single Elimination crowns one winner per pod, co-equal: calling those "final
        // results" with a 1st place each would read as a single champion.
        var title = tournament.Format == TournamentFormat.ModifiedSingleElimination
            ? "Qualifiers"
            : "Final results";

        return new ExportTable(
            title,
            new[] { "Place", "Entrant", "Prize ($)" },
            rows.Select(row => (IReadOnlyList<string>)new[]
            {
                PlaceLabel(row.PlaceRangeStart, row.PlaceRangeEnd),
                row.Entrant.DisplayName,
                Money(row.Payout)
            }).ToList());
    }

    /// <summary>
    /// The pay table as a sheet: every place that pays a prize now, what it pays, what was recorded as
    /// handed over and when it was recorded - the local day and time. Same call the money window's paid list makes
    /// (<see cref="PrizePayoutService.ComputePayouts"/>), so the printed sheet and the screen can't
    /// disagree. Null when no place pays anything - an elimination bracket before its final, or a
    /// tournament with no fee or places set.
    /// </summary>
    public static ExportTable? Payouts(Tournament tournament)
    {
        var rows = PrizePayoutService.ComputePayouts(tournament)
            .Where(row => row.Payout > 0m)
            .OrderBy(row => row.PlaceRangeStart)
            .ThenBy(row => row.Entrant.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (rows.Count == 0)
        {
            return null;
        }

        return new ExportTable(
            "Payouts",
            new[] { "Place", "Entrant", "Prize ($)", "Paid ($)", "Paid at" },
            rows.Select(row => (IReadOnlyList<string>)new[]
            {
                PlaceLabel(row.PlaceRangeStart, row.PlaceRangeEnd),
                row.Entrant.DisplayName,
                Money(row.Payout),
                row.Entrant.PrizePaid > 0m ? Money(row.Entrant.PrizePaid) : string.Empty,
                PaidOn(row.Entrant)
            }).ToList());
    }

    /// <summary>
    /// The live standings panel as a table, for the formats that keep one: Round Robin, Ring Game and
    /// Chip Tournament. Elimination brackets have no standings - their finishing order is the final
    /// results - so this returns null for them.
    /// </summary>
    public static ExportTable? Standings(Tournament tournament)
    {
        switch (tournament.Format)
        {
            case TournamentFormat.RoundRobin:
            {
                var rows = RoundRobinStandingsService.ComputeStandings(tournament)
                    .Select((row, index) => (IReadOnlyList<string>)new[]
                    {
                        (index + 1).ToString(CultureInfo.InvariantCulture),
                        row.Entrant.DisplayName,
                        row.Wins.ToString(CultureInfo.InvariantCulture),
                        row.Losses.ToString(CultureInfo.InvariantCulture),
                        row.GamesWon.ToString(CultureInfo.InvariantCulture),
                        row.GamesLost.ToString(CultureInfo.InvariantCulture),
                        Signed(row.PointDifferential),
                        Percent(row.GamesWonPercentage)
                    })
                    .ToList();

                return new ExportTable(
                    "Standings",
                    new[] { "Place", "Entrant", "Wins", "Losses", "Games won", "Games lost", "Game +/-", "Games won %" },
                    rows);
            }

            case TournamentFormat.RingGame:
            {
                var rows = RingGameService.ComputeStandings(tournament)
                    .Select(row => (IReadOnlyList<string>)new[]
                    {
                        row.RotationPosition.ToString(CultureInfo.InvariantCulture),
                        row.Entrant.DisplayName,
                        Money(row.BuyInTotal),
                        Money(row.Winnings),
                        Money(row.Net),
                        row.IsCashedOut ? "Yes" : "No"
                    })
                    .ToList();

                return new ExportTable(
                    "Standings",
                    new[] { "Rotation", "Entrant", "Buy-in ($)", "Winnings ($)", "Net ($)", "Cashed out" },
                    rows);
            }

            case TournamentFormat.ChipTournament:
            {
                var rows = ChipGameService.ComputeStandings(tournament)
                    .Select(row => (IReadOnlyList<string>)new[]
                    {
                        row.Place?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                        row.Entrant.DisplayName,
                        row.ChipsRemaining.ToString(CultureInfo.InvariantCulture),
                        row.MatchesWon.ToString(CultureInfo.InvariantCulture),
                        row.MatchesPlayed.ToString(CultureInfo.InvariantCulture),
                        PercentHundred(row.WinPercentage),
                        row.IsEliminated ? "Yes" : string.Empty
                    })
                    .ToList();

                return new ExportTable(
                    "Standings",
                    new[] { "Place", "Entrant", "Chips left", "Matches won", "Matches played", "Win %", "Out" },
                    rows);
            }

            default:
                return null;
        }
    }

    /// <summary>
    /// What each table did, as a table: matches run, average match length in whole minutes, and how
    /// many of its matches had their result reopened. Null when the tournament has no tables or has
    /// not finished a match on one yet - there is nothing to report before a match has been played,
    /// and a sheet of zeros would read as a broken export.
    /// </summary>
    public static ExportTable? TableHistory(Tournament tournament)
    {
        if (tournament.Tables.Count == 0)
        {
            return null;
        }

        var history = TableHistoryService.Build(tournament);
        if (!history.Any(table => table.MatchesRun > 0))
        {
            return null;
        }

        return new ExportTable(
            "Table history",
            new[] { "Table", "Matches run", "Average (min)", "Disputes" },
            history.Select(table => (IReadOnlyList<string>)new[]
            {
                table.TableLabel,
                table.MatchesRun.ToString(CultureInfo.InvariantCulture),
                table.AverageDuration is { } average
                    ? Math.Max(1, (int)Math.Round(average.TotalMinutes)).ToString(CultureInfo.InvariantCulture)
                    : string.Empty,
                table.Disputes.ToString(CultureInfo.InvariantCulture)
            }).ToList());
    }

    /// <summary>The export page's header for a tournament and the sections chosen for it.</summary>
    public static TournamentExportDocument BuildDocument(
        Tournament tournament,
        IEnumerable<ExportTable> tables,
        DateTime exportedAtLocal) =>
        new()
        {
            Title = tournament.Name,
            Subtitle = Describe(tournament),
            DateLine = DescribeDate(tournament),
            Tables = tables.ToList(),
            ExportedAtLocal = exportedAtLocal
        };

    /// <summary>"Event date: 8 December 2026", or - for a tournament set up before the date was
    /// recorded - the creation date, said plainly so a printed sheet never claims a wrong date.</summary>
    public static string DescribeDate(Tournament tournament) =>
        tournament.EventDate is { } date
            ? $"Event date: {FormatDate(date)}"
            : $"Event date not recorded (created {FormatDate(DateOnly.FromDateTime(tournament.CreatedAtUtc.ToLocalTime()))})";

    /// <summary>"Single Elimination · 8-Ball · 4 entrants" - format, game and field size.</summary>
    public static string Describe(Tournament tournament)
    {
        var playing = tournament.Entrants.Count(e => !e.IsWaitlisted);
        return string.Join(
            "  ·  ",
            FormatLabel(tournament.Format),
            GameLabel(tournament.GameType),
            playing == 1 ? "1 entrant" : $"{playing} entrants");
    }

    /// <summary>
    /// The file name an export starts from: the tournament name and its event date, with anything a
    /// file system won't take replaced. A saved name is only a suggestion - the user can edit it in
    /// the save dialog - so this never fails, it only has to be legal and recognisable.
    /// </summary>
    public static string FileStem(Tournament tournament)
    {
        var date = tournament.EventDate ?? DateOnly.FromDateTime(tournament.CreatedAtUtc.ToLocalTime());
        var stem = $"{tournament.Name} {date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            stem = stem.Replace(invalid, '-');
        }

        return stem.Trim();
    }

    /// <summary>A table as CSV: a header row then one row per line, CRLF line endings (what Excel
    /// expects), and a cell quoted only when it has to be. No title row - the file name and the
    /// column headers say what it is, and a stray heading line breaks a spreadsheet import.</summary>
    public static string ToCsv(ExportTable table)
    {
        var builder = new StringBuilder();
        AppendCsvRow(builder, table.Headers);
        foreach (var row in table.Rows)
        {
            AppendCsvRow(builder, row);
        }

        return builder.ToString();
    }

    /// <summary>
    /// The whole export as a single self-contained HTML page: a title block, one section per table,
    /// and print rules that fit it on paper (repeating header rows off, section breaks kept together,
    /// the browser's own print hint line hidden). Every value is escaped - a player's name is user
    /// input and goes straight into the page.
    /// </summary>
    public static string ToHtml(TournamentExportDocument document)
    {
        var builder = new StringBuilder();
        builder.AppendLine("<!DOCTYPE html>");
        builder.AppendLine("<html lang=\"en\">");
        builder.AppendLine("<head>");
        builder.AppendLine("<meta charset=\"utf-8\" />");
        builder.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\" />");
        builder.Append("<title>");
        builder.Append(Escape(document.Title));
        builder.AppendLine("</title>");
        builder.AppendLine("<style>");
        builder.AppendLine(Css);
        builder.AppendLine("</style>");
        builder.AppendLine("</head>");
        builder.AppendLine("<body>");

        builder.AppendLine("<header>");
        builder.Append("<h1>");
        builder.Append(Escape(document.Title));
        builder.AppendLine("</h1>");
        builder.Append("<p class=\"meta\">");
        builder.Append(Escape(document.Subtitle));
        builder.AppendLine("</p>");
        builder.Append("<p class=\"meta\">");
        builder.Append(Escape(document.DateLine));
        builder.AppendLine("</p>");
        builder.AppendLine("</header>");

        foreach (var table in document.Tables)
        {
            builder.AppendLine("<section>");
            builder.Append("<h2>");
            builder.Append(Escape(table.Title));
            builder.AppendLine("</h2>");

            if (table.Rows.Count == 0)
            {
                builder.AppendLine("<p class=\"empty\">Nothing to show yet.</p>");
            }
            else
            {
                builder.AppendLine("<table>");
                builder.AppendLine("<thead><tr>");
                foreach (var header in table.Headers)
                {
                    builder.Append("<th>");
                    builder.Append(Escape(header));
                    builder.AppendLine("</th>");
                }

                builder.AppendLine("</tr></thead>");
                builder.AppendLine("<tbody>");
                foreach (var row in table.Rows)
                {
                    builder.AppendLine("<tr>");
                    foreach (var cell in row)
                    {
                        builder.Append("<td>");
                        builder.Append(Escape(cell));
                        builder.AppendLine("</td>");
                    }

                    builder.AppendLine("</tr>");
                }

                builder.AppendLine("</tbody>");
                builder.AppendLine("</table>");
            }

            builder.AppendLine("</section>");
        }

        builder.AppendLine("<p class=\"hint\">Use your browser's Print command (Ctrl+P) to print this page.</p>");
        builder.Append("<footer>Exported ");
        builder.Append(document.ExportedAtLocal.ToString("d MMMM yyyy HH:mm", CultureInfo.InvariantCulture));
        builder.AppendLine(" by Pool Tournament Manager</footer>");
        builder.AppendLine("</body>");
        builder.AppendLine("</html>");
        return builder.ToString();
    }

    /// <summary>The default file name for an export, e.g. "Forfeit check 2026-12-08.html".</summary>
    public static string DefaultFileName(Tournament tournament, string extension) =>
        $"{FileStem(tournament)}.{extension.TrimStart('.')}";

    private static string PlaceLabel(int start, int end) =>
        start == end
            ? start.ToString(CultureInfo.InvariantCulture)
            : $"{start.ToString(CultureInfo.InvariantCulture)}-{end.ToString(CultureInfo.InvariantCulture)}";

    private static string Money(decimal amount) => amount.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>When a place's prize was recorded as paid - the local day and the 24-hour time, so
    /// two prizes paid in one evening read apart - and whether the tick was later taken back. The
    /// amount and the time stay on the entrant, so the sheet keeps that hand-out on its record.
    /// Empty while nothing was ever recorded.</summary>
    private static string PaidOn(TournamentEntrant entrant)
    {
        if (entrant.PrizePaidAtUtc is not { } paidAtUtc)
        {
            return string.Empty;
        }

        var paidAt = paidAtUtc.ToLocalTime();
        var stamp = $"{FormatDate(DateOnly.FromDateTime(paidAt))} "
            + paidAt.ToString("HH:mm", CultureInfo.InvariantCulture);
        return entrant.PrizePaidClearedAtUtc is null ? stamp : $"{stamp} (taken back)";
    }

    private static string Signed(int value) => value > 0 ? "+" + value.ToString(CultureInfo.InvariantCulture) : value.ToString(CultureInfo.InvariantCulture);

    /// <summary>A 0-1 ratio as a whole percentage - "62%", the same rounding the standings panels
    /// use (their P0 format), so the sheet and the screen can't disagree by a decimal.</summary>
    private static string Percent(double ratio) => PercentHundred(ratio * 100d);

    private static string PercentHundred(double percent) =>
        percent.ToString("0", CultureInfo.InvariantCulture) + "%";

    private static string FormatDate(DateOnly date) =>
        date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

    private static void AppendCsvRow(StringBuilder builder, IReadOnlyList<string> cells)
    {
        for (var i = 0; i < cells.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(',');
            }

            builder.Append(EscapeCsv(cells[i]));
        }

        builder.Append("\r\n");
    }

    /// <summary>
    /// RFC 4180 quoting: a cell is quoted only when it has to be, and an inner quote is doubled. A
    /// player called "Smith, Jr." or a team name with a quote in it is the whole reason this exists.
    /// </summary>
    private static string EscapeCsv(string value) =>
        value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;

    private static string Escape(string value) => value
        .Replace("&", "&amp;")
        .Replace("<", "&lt;")
        .Replace(">", "&gt;")
        .Replace("\"", "&quot;");

    private static string FormatLabel(TournamentFormat format) => format switch
    {
        TournamentFormat.SingleElimination => "Single Elimination",
        TournamentFormat.DoubleElimination => "Double Elimination",
        TournamentFormat.ModifiedSingleElimination => "Modified Single Elimination",
        TournamentFormat.RoundRobin => "Round Robin",
        TournamentFormat.RingGame => "Ring Game",
        TournamentFormat.ChipTournament => "Chip Tournament",
        _ => format.ToString()
    };

    private static string GameLabel(GameType gameType) => gameType switch
    {
        GameType.EightBall => "8-Ball",
        GameType.NineBall => "9-Ball",
        GameType.TenBall => "10-Ball",
        _ => gameType.ToString()
    };

    /// <summary>Page and print styling. Deliberately plain and self-contained: the page is opened
    /// from disk with no network, so no web font or CDN stylesheet.</summary>
    private const string Css = """
        :root { color-scheme: light dark; }
        body {
          font-family: "Segoe UI", system-ui, -apple-system, sans-serif;
          max-width: 900px; margin: 28px auto; padding: 0 20px;
          color: #1b1b1b; background: #ffffff; line-height: 1.4;
        }
        h1 { font-size: 26px; margin: 0 0 4px; }
        h2 { font-size: 18px; margin: 26px 0 8px; page-break-after: avoid; }
        .meta { margin: 2px 0; color: #555; }
        table { width: 100%; border-collapse: collapse; }
        th, td { border: 1px solid #9a9a9a; padding: 5px 9px; text-align: left; font-size: 14px; }
        th { background: #ededed; }
        tbody tr:nth-child(even) td { background: #f7f7f7; }
        .empty { color: #666; font-style: italic; }
        .hint { margin-top: 26px; font-size: 12px; color: #666; }
        footer { margin-top: 22px; font-size: 12px; color: #666; }
        @media print {
          body { max-width: none; margin: 0; }
          .hint { display: none; }
          section { page-break-inside: avoid; }
          th { background: #ededed !important; print-color-adjust: exact; -webkit-print-color-adjust: exact; }
        }
        @media (prefers-color-scheme: dark) {
          body { background: #1b1b1b; color: #eaeaea; }
          .meta, .hint, footer, .empty { color: #b0b0b0; }
          th { background: #333333; }
          td { border-color: #6a6a6a; }
          tbody tr:nth-child(even) td { background: #242424; }
        }
        """;
}
