using System.Net;
using System.Net.Http;
using System.Text;
using Microsoft.EntityFrameworkCore;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Services;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The update check: one GET against the project's latest published release, compared with the
/// running version. A newer release is reported with its tag and page; the current or an older one
/// is not an update; no release yet, a bad reply, a server error or no network are all quiet
/// failures (being offline must never look like a problem in the app). The header notice follows
/// only a definite answer, so a failed check cannot erase a real one.
/// </summary>
public class UpdateCheckTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-update-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext() =>
        new(new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options);

    public UpdateCheckTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpResponseMessage> _respond;

        public StubHandler(Func<HttpResponseMessage> respond) => _respond = respond;

        public Uri? LastUri { get; private set; }
        public string? LastUserAgent { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastUri = request.RequestUri;
            LastUserAgent = request.Headers.UserAgent.ToString();
            return Task.FromResult(_respond());
        }
    }

    private static HttpResponseMessage Reply(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static string Release(string tag, string url = "https://example.test/release") =>
        $$"""{"tag_name":"{{tag}}","html_url":"{{url}}"}""";

    private static UpdateCheckService Service(StubHandler handler) => new(new HttpClient(handler));

    [Fact]
    public async Task ANewerRelease_IsReportedWithItsTagAndPage()
    {
        var handler = new StubHandler(() => Reply(Release("v0.81", "https://example.test/releases/v0.81")));

        var result = await Service(handler).CheckAsync(new Version(0, 80));

        Assert.Equal(UpdateCheckStatus.UpdateAvailable, result.Status);
        Assert.Equal("0.81", result.LatestTag);
        Assert.Equal("https://example.test/releases/v0.81", result.ReleaseUrl);
        Assert.Equal(new Uri(UpdateCheckService.LatestReleaseEndpoint), handler.LastUri);
        // GitHub's API rejects a request without a User-Agent.
        Assert.Contains("PoolTournamentManager", handler.LastUserAgent);
    }

    [Fact]
    public async Task TheSameOrAnOlderRelease_IsNotAnUpdate()
    {
        var same = await Service(new StubHandler(() => Reply(Release("v0.80"))))
            .CheckAsync(new Version(0, 80));
        Assert.Equal(UpdateCheckStatus.UpToDate, same.Status);

        var older = await Service(new StubHandler(() => Reply(Release("v0.61.3"))))
            .CheckAsync(new Version(0, 80));
        Assert.Equal(UpdateCheckStatus.UpToDate, older.Status);
    }

    [Fact]
    public async Task NoPublishedReleaseYet_IsItsOwnQuietAnswer()
    {
        var result = await Service(new StubHandler(() => new HttpResponseMessage(HttpStatusCode.NotFound)))
            .CheckAsync(new Version(0, 80));

        Assert.Equal(UpdateCheckStatus.NoPublishedRelease, result.Status);
        Assert.Null(result.ReleaseUrl);
    }

    [Fact]
    public async Task ABadReply_OrNoNetwork_IsAFailure_ThatNeverThrows()
    {
        var garbage = await Service(new StubHandler(() => Reply("this is not json")))
            .CheckAsync(new Version(0, 80));
        Assert.Equal(UpdateCheckStatus.Failed, garbage.Status);

        var serverError = await Service(new StubHandler(() => Reply("{}", HttpStatusCode.InternalServerError)))
            .CheckAsync(new Version(0, 80));
        Assert.Equal(UpdateCheckStatus.Failed, serverError.Status);

        var offline = await Service(new StubHandler(() => throw new HttpRequestException("no network")))
            .CheckAsync(new Version(0, 80));
        Assert.Equal(UpdateCheckStatus.Failed, offline.Status);
    }

    [Fact]
    public void TagsAndBuildVersions_AllReadAsTheSameNumber()
    {
        Assert.Equal(new Version(0, 61, 3), AppVersion.Parse("v0.61.3"));
        Assert.Equal(new Version(0, 80), AppVersion.Parse("0.80+build.5"));
        Assert.Equal(new Version(0, 80), AppVersion.Parse(" V0.80 "));
        Assert.Null(AppVersion.Parse("release"));
        Assert.Null(AppVersion.Parse(null));
    }

    private sealed class StubUpdateCheck : IUpdateCheckService
    {
        public UpdateCheckResult Result { get; set; } = UpdateCheckResult.Failed;
        public Version? AskedFor { get; private set; }

        public Task<UpdateCheckResult> CheckAsync(Version currentVersion, CancellationToken cancellationToken = default)
        {
            AskedFor = currentVersion;
            return Task.FromResult(Result);
        }
    }

    private MainWindowViewModel NewViewModel(StubUpdateCheck updateCheck)
    {
        var ctx = NewContext();
        var playerRepo = new PlayerRepository(ctx);
        var teamRepo = new TeamRepository(ctx);
        var tournamentRepo = new TournamentRepository(ctx);
        var tournament = new TournamentViewModel(
            tournamentRepo, playerRepo, teamRepo,
            new BracketGenerationService(), new RoundRobinSchedulingService(),
            new RingGameService(), new ChipGameService(), new TournamentStateService(tournamentRepo));
        return new MainWindowViewModel(
            playerRepo, teamRepo, tournamentRepo, tournament, new ThemeService(), updateCheck);
    }

    [Fact]
    public async Task TheHeaderNotice_FollowsOnlyADefiniteAnswer()
    {
        var stub = new StubUpdateCheck
        {
            Result = new UpdateCheckResult(
                UpdateCheckStatus.UpdateAvailable, "0.81", "https://example.test/releases/v0.81")
        };
        var vm = NewViewModel(stub);

        await vm.CheckForUpdatesAsync();

        Assert.True(vm.HasUpdateNotice);
        Assert.Equal("Update v0.81 available", vm.UpdateNotice);
        Assert.Equal("https://example.test/releases/v0.81", vm.UpdateUrl);
        Assert.Equal(AppVersion.Current, stub.AskedFor);

        // A failed check (offline, say) leaves the real notice alone.
        stub.Result = UpdateCheckResult.Failed;
        await vm.CheckForUpdatesAsync();
        Assert.True(vm.HasUpdateNotice);

        // A definite "up to date" clears it - the app was updated and reopened.
        stub.Result = new UpdateCheckResult(UpdateCheckStatus.UpToDate, "0.81", null);
        await vm.CheckForUpdatesAsync();
        Assert.False(vm.HasUpdateNotice);
        Assert.Null(vm.UpdateUrl);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
        {
            if (File.Exists(file))
            {
                try { File.Delete(file); } catch { }
            }
        }
    }
}
