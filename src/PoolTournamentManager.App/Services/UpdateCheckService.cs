using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace PoolTournamentManager.App.Services;

/// <summary>What one update check found.</summary>
public enum UpdateCheckStatus
{
    /// <summary>The published release is this app's version or older.</summary>
    UpToDate,

    /// <summary>A newer release is published; <see cref="UpdateCheckResult.LatestTag"/> and
    /// <see cref="UpdateCheckResult.ReleaseUrl"/> say which one.</summary>
    UpdateAvailable,

    /// <summary>The project has no published release yet, so there is nothing to compare with.</summary>
    NoPublishedRelease,

    /// <summary>The check could not be made - no network, a timeout, a bad response. Never an error
    /// the user has to act on: being offline is not a fault in the app.</summary>
    Failed,
}

/// <summary>One check's answer: the status, the published tag (without its "v") and the page a
/// person can open to read about it.</summary>
public sealed record UpdateCheckResult(UpdateCheckStatus Status, string? LatestTag, string? ReleaseUrl)
{
    public static readonly UpdateCheckResult Failed = new(UpdateCheckStatus.Failed, null, null);
}

/// <summary>Checks the published releases for a newer version. Separated from the view-model so a
/// test never needs the network.</summary>
public interface IUpdateCheckService
{
    Task<UpdateCheckResult> CheckAsync(Version currentVersion, CancellationToken cancellationToken = default);
}

/// <summary>
/// The update check itself: one GET against the project's latest GitHub release, compared with the
/// running version. The release's tag is the version the app is built with ("v0.80"), and its
/// html_url is the page to open. GitHub's release API excludes drafts and pre-releases from
/// "latest", so a pre-release never offers itself as an update.
///
/// Every failure is reported as <see cref="UpdateCheckStatus.Failed"/> rather than thrown: this runs
/// in the background at startup, and a machine with no internet must start exactly as it does with
/// one. Only a definitive answer (a newer release, or the current one) changes what the user sees.
/// </summary>
public sealed class UpdateCheckService : IUpdateCheckService
{
    public const string LatestReleaseEndpoint =
        "https://api.github.com/repos/atomictikijim/pool-tournament-tracker/releases/latest";

    private static readonly HttpClient SharedClient = new() { Timeout = TimeSpan.FromSeconds(6) };

    private readonly HttpClient _httpClient;

    public UpdateCheckService(HttpClient? httpClient = null) => _httpClient = httpClient ?? SharedClient;

    public async Task<UpdateCheckResult> CheckAsync(
        Version currentVersion,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseEndpoint);
            // GitHub's API refuses a request with no User-Agent, and asks for the versioned media type.
            request.Headers.UserAgent.ParseAdd("PoolTournamentManager");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new UpdateCheckResult(UpdateCheckStatus.NoPublishedRelease, null, null);
            }

            if (!response.IsSuccessStatusCode)
            {
                return UpdateCheckResult.Failed;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            var root = json.RootElement;
            var tag = root.TryGetProperty("tag_name", out var tagElement) ? tagElement.GetString() : null;
            var url = root.TryGetProperty("html_url", out var urlElement) ? urlElement.GetString() : null;

            if (AppVersion.Parse(tag) is not { } latest || string.IsNullOrWhiteSpace(url))
            {
                return UpdateCheckResult.Failed;
            }

            var label = tag!.Trim().TrimStart('v', 'V');
            return latest > currentVersion
                ? new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, label, url)
                : new UpdateCheckResult(UpdateCheckStatus.UpToDate, label, url);
        }
        catch (Exception)
        {
            // No network, a timeout, a proxy in the way or a body that is not JSON: none of these is
            // the user's problem, and none may stop the app from opening.
            return UpdateCheckResult.Failed;
        }
    }
}
