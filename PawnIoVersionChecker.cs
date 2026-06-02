using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;

namespace TempOverlay;

internal abstract record PawnIoCheckResult
{
    internal sealed record UpToDate(string Tag) : PawnIoCheckResult;
    internal sealed record NewerAvailable(string PinnedTag, string LatestTag, string ReleaseUrl) : PawnIoCheckResult;
    internal sealed record Failed(string Message) : PawnIoCheckResult;
}

internal sealed class PawnIoVersionChecker
{
    private const string LatestReleaseApi = "https://api.github.com/repos/namazso/PawnIO.Setup/releases/latest";
    private const string ReleasePageBase = "https://github.com/namazso/PawnIO.Setup/releases/tag/";

    private static readonly HttpClient SharedClient = CreateHttpClient();

    private readonly string _pinnedTag;
    private readonly Func<CancellationToken, Task<string>> _fetchLatestTagAsync;

    internal PawnIoVersionChecker()
        : this(ExtractPinnedTag(PawnIoInstaller.OfficialInstallerUri), FetchLatestTagAsync)
    {
    }

    internal PawnIoVersionChecker(string pinnedTag, Func<CancellationToken, Task<string>> fetchLatestTagAsync)
    {
        _pinnedTag = pinnedTag;
        _fetchLatestTagAsync = fetchLatestTagAsync;
    }

    internal string PinnedTag => _pinnedTag;

    internal async Task<PawnIoCheckResult> CheckAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var latest = await _fetchLatestTagAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(latest))
                return new PawnIoCheckResult.Failed("Upstream did not return a tag.");

            if (string.Equals(latest, _pinnedTag, StringComparison.Ordinal))
                return new PawnIoCheckResult.UpToDate(_pinnedTag);

            var releaseUrl = ReleasePageBase + Uri.EscapeDataString(latest);
            return new PawnIoCheckResult.NewerAvailable(_pinnedTag, latest, releaseUrl);
        }
        catch (OperationCanceledException)
        {
            return new PawnIoCheckResult.Failed("Check was cancelled.");
        }
        catch (Exception ex)
        {
            AppLogger.Error($"PawnIoVersionChecker.CheckAsync failed: {ex.Message}");
            return new PawnIoCheckResult.Failed(ex.Message);
        }
    }

    internal static string ExtractPinnedTag(Uri installerUri)
    {
        var segments = installerUri.Segments;
        for (int i = 0; i < segments.Length - 1; i++)
        {
            if (segments[i].TrimEnd('/') == "download")
                return segments[i + 1].TrimEnd('/');
        }
        throw new InvalidOperationException($"Could not extract pinned tag from installer URI: {installerUri}");
    }

    private static async Task<string> FetchLatestTagAsync(CancellationToken cancellationToken)
    {
        using var response = await SharedClient.GetAsync(LatestReleaseApi, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        if (!doc.RootElement.TryGetProperty("tag_name", out var tagElement))
            return string.Empty;
        return tagElement.GetString() ?? string.Empty;
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1.0";
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"TempOverlay/{version}");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }
}
