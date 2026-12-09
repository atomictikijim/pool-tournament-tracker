using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>What an export is written as: one printable page, or one spreadsheet file per section.</summary>
public enum ExportFormat
{
    Html,
    Csv
}

/// <summary>
/// The Export dialog's state and file work: which of the three sections the tournament actually has,
/// which ones are ticked, and what gets written where. The tables themselves come from
/// <see cref="TournamentExportService"/> (the same calls the tab's panels use) plus the tab's own
/// round-sheet rows, so an export can't disagree with the screen.
///
/// A section is offered only when the format has it and it has something to say: an elimination
/// bracket has no standings panel and its finishing places don't exist until the deciding match is
/// in, so both stay unticked and disabled with a line explaining why. All file work is here rather
/// than in the window so it can be tested without a dialog.
/// </summary>
public sealed partial class ExportViewModel : ObservableObject
{
    private static readonly UTF8Encoding Utf8WithBom = new(encoderShouldEmitUTF8Identifier: true);

    private readonly Tournament _tournament;
    private readonly DateTime _exportedAtLocal;

    public ExportViewModel(Tournament tournament, RoundTableSheetViewModel? roundSheet, DateTime? exportedAtLocal = null)
    {
        _tournament = tournament;
        _exportedAtLocal = exportedAtLocal ?? DateTime.Now;

        FinalResultsTable = TournamentExportService.FinalResults(tournament);
        PayoutsTable = TournamentExportService.Payouts(tournament);
        StandingsTable = TournamentExportService.Standings(tournament);
        RoundSheetTable = BuildRoundSheetTable(roundSheet);
        TableHistoryTable = TournamentExportService.TableHistory(tournament);

        _exportFinalResults = FinalResultsTable is not null;
        _exportPayouts = PayoutsTable is not null;
        _exportStandings = StandingsTable is not null;
        _exportRoundSheet = RoundSheetTable is not null;
        _exportTableHistory = TableHistoryTable is not null;
    }

    public string TournamentName => _tournament.Name;

    /// <summary>"Double Elimination · 8-Ball · 4 entrants" - the same line the export page carries.</summary>
    public string HeaderLine => TournamentExportService.Describe(_tournament);

    /// <summary>"Event date: 8 December 2026", or a plain note that it was never recorded.</summary>
    public string DateLine => TournamentExportService.DescribeDate(_tournament);

    public ExportTable? FinalResultsTable { get; }

    /// <summary>Each funded place with what it pays, what was recorded as paid and the day.</summary>
    public ExportTable? PayoutsTable { get; }

    public ExportTable? StandingsTable { get; }

    public ExportTable? RoundSheetTable { get; }

    /// <summary>What each table ran, its average match length and its reopened results.</summary>
    public ExportTable? TableHistoryTable { get; }

    public bool HasFinalResults => FinalResultsTable is not null;

    public bool HasPayouts => PayoutsTable is not null;

    public bool HasStandings => StandingsTable is not null;

    public bool HasRoundSheet => RoundSheetTable is not null;

    public bool HasTableHistory => TableHistoryTable is not null;

    /// <summary>Why "Final results" is greyed out, or empty when it is available.</summary>
    public string FinalResultsHint => HasFinalResults
        ? string.Empty
        : "Finishing places appear once the deciding match is recorded.";

    /// <summary>Why "Payouts" is greyed out, or empty when it is available.</summary>
    public string PayoutsHint => HasPayouts
        ? string.Empty
        : "Payouts appear once a place has a prize to pay.";

    public string StandingsHint => HasStandings
        ? string.Empty
        : "Only Round Robin, Ring Game and Chip Tournament keep standings.";

    public string RoundSheetHint => HasRoundSheet
        ? string.Empty
        : "There is no round left to play on the board.";

    public string TableHistoryHint => HasTableHistory
        ? string.Empty
        : _tournament.Tables.Count == 0
            ? "This tournament has no tables."
            : "Table history appears once a match has been played on a table.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExport))]
    private bool _exportFinalResults;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExport))]
    private bool _exportPayouts;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExport))]
    private bool _exportStandings;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExport))]
    private bool _exportRoundSheet;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExport))]
    private bool _exportTableHistory;

    [ObservableProperty]
    private ExportFormat _selectedFormat = ExportFormat.Html;

    /// <summary>True while the page is exported as HTML - bound to the two radio buttons.</summary>
    public bool IsHtmlSelected
    {
        get => SelectedFormat == ExportFormat.Html;
        set
        {
            if (value)
            {
                SelectedFormat = ExportFormat.Html;
            }
        }
    }

    public bool IsCsvSelected
    {
        get => SelectedFormat == ExportFormat.Csv;
        set
        {
            if (value)
            {
                SelectedFormat = ExportFormat.Csv;
            }
        }
    }

    /// <summary>Opening a printed page in the browser is the print path; opening a spreadsheet is not
    /// offered, since a CSV export is several files.</summary>
    public bool ShowOpenAfterExport => IsHtmlSelected;

    [ObservableProperty]
    private bool _openAfterExport = true;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    public bool CanExport =>
        (ExportFinalResults && HasFinalResults)
        || (ExportPayouts && HasPayouts)
        || (ExportStandings && HasStandings)
        || (ExportRoundSheet && HasRoundSheet)
        || (ExportTableHistory && HasTableHistory);

    /// <summary>The name the save dialog starts from: the tournament and its event date.</summary>
    public string DefaultFileName => TournamentExportService.DefaultFileName(
        _tournament, IsHtmlSelected ? "html" : "csv");

    partial void OnSelectedFormatChanged(ExportFormat value)
    {
        OnPropertyChanged(nameof(IsHtmlSelected));
        OnPropertyChanged(nameof(IsCsvSelected));
        OnPropertyChanged(nameof(ShowOpenAfterExport));
        OnPropertyChanged(nameof(DefaultFileName));
    }

    public TournamentExportDocument BuildDocument() =>
        TournamentExportService.BuildDocument(_tournament, SelectedTables().Select(s => s.Table), _exportedAtLocal);

    /// <summary>
    /// Writes the export. An HTML export is one file at the chosen path. A CSV export is one file per
    /// selected section, named after the chosen file plus the section, so three sections leave three
    /// CSVs side by side instead of one file with three tables stacked in it (which no spreadsheet
    /// imports cleanly). Returns what was written; an empty result means nothing was, and
    /// <see cref="StatusMessage"/> says why.
    /// </summary>
    public IReadOnlyList<string> Export(string path)
    {
        var sections = SelectedTables();
        if (sections.Count == 0)
        {
            StatusMessage = "Tick at least one section to export.";
            return Array.Empty<string>();
        }

        var written = new List<string>();
        if (SelectedFormat == ExportFormat.Html)
        {
            Write(path, TournamentExportService.ToHtml(BuildDocument()));
            written.Add(path);
            StatusMessage = $"Exported {Path.GetFileName(path)}.";
        }
        else
        {
            foreach (var (suffix, table) in sections)
            {
                var file = CsvPathFor(path, suffix);
                Write(file, TournamentExportService.ToCsv(table));
                written.Add(file);
            }

            StatusMessage = written.Count == 1
                ? $"Exported {Path.GetFileName(written[0])}."
                : $"Exported {written.Count} CSV files beside {Path.GetFileName(path)}.";
        }

        return written;
    }

    /// <summary>The selected sections in the order the dialog lists them, with the file-name suffix
    /// each one takes in a CSV export.</summary>
    private List<(string Suffix, ExportTable Table)> SelectedTables()
    {
        var tables = new List<(string, ExportTable)>();
        if (ExportFinalResults && FinalResultsTable is { } results)
        {
            tables.Add(("final-results", results));
        }

        if (ExportPayouts && PayoutsTable is { } payouts)
        {
            tables.Add(("payouts", payouts));
        }

        if (ExportStandings && StandingsTable is { } standings)
        {
            tables.Add(("standings", standings));
        }

        if (ExportRoundSheet && RoundSheetTable is { } sheet)
        {
            tables.Add(("round-sheet", sheet));
        }

        if (ExportTableHistory && TableHistoryTable is { } history)
        {
            tables.Add(("table-history", history));
        }

        return tables;
    }

    /// <summary>The round sheet as an export table: only the matches still on it, in the sheet's own
    /// order and numbering, with the table each is on or is waiting for.</summary>
    private static ExportTable? BuildRoundSheetTable(RoundTableSheetViewModel? sheet)
    {
        if (sheet is null)
        {
            return null;
        }

        var rows = sheet.Matches
            .Select(row => (IReadOnlyList<string>)new[]
            {
                row.NumberLabel,
                row.Description,
                row.Match.TableLabel ?? string.Empty,
                row.IsInProgress ? $"In progress  ·  {row.Match.ElapsedLabel}" : "To play"
            })
            .ToList();

        return new ExportTable(
            $"Round table sheet - {sheet.Title}",
            new[] { "Match", "Players", "Table", "State" },
            rows);
    }

    private static string CsvPathFor(string chosenPath, string suffix)
    {
        var directory = Path.GetDirectoryName(chosenPath) ?? string.Empty;
        var stem = Path.GetFileNameWithoutExtension(chosenPath);
        return Path.Combine(directory, $"{stem}-{suffix}.csv");
    }

    /// <summary>UTF-8 with a BOM: without it Excel reads an accented name in a CSV as mojibake, and a
    /// player's name is the one thing in the file that must survive.</summary>
    private static void Write(string path, string content) => File.WriteAllText(path, content, Utf8WithBom);
}
