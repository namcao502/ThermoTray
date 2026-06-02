namespace TempOverlay.Tests;

public class PawnIoVersionCheckerTests
{
    [Fact]
    public void ExtractPinnedTag_parses_official_installer_uri()
    {
        var uri = new Uri("https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe");

        Assert.Equal("2.2.0", PawnIoVersionChecker.ExtractPinnedTag(uri));
    }

    [Fact]
    public void ExtractPinnedTag_handles_tag_with_v_prefix()
    {
        var uri = new Uri("https://github.com/namazso/PawnIO.Setup/releases/download/v3.0.0/PawnIO_setup.exe");

        Assert.Equal("v3.0.0", PawnIoVersionChecker.ExtractPinnedTag(uri));
    }

    [Fact]
    public void ExtractPinnedTag_throws_when_no_download_segment_present()
    {
        var uri = new Uri("https://example.com/somewhere/else.exe");

        Assert.Throws<InvalidOperationException>(() => PawnIoVersionChecker.ExtractPinnedTag(uri));
    }

    [Fact]
    public async Task CheckAsync_returns_UpToDate_when_tags_match()
    {
        var checker = new PawnIoVersionChecker("2.2.0", _ => Task.FromResult("2.2.0"));

        var result = await checker.CheckAsync();

        var upToDate = Assert.IsType<PawnIoCheckResult.UpToDate>(result);
        Assert.Equal("2.2.0", upToDate.Tag);
    }

    [Fact]
    public async Task CheckAsync_returns_NewerAvailable_with_release_page_url_when_upstream_is_ahead()
    {
        var checker = new PawnIoVersionChecker("2.2.0", _ => Task.FromResult("2.3.0"));

        var result = await checker.CheckAsync();

        var newer = Assert.IsType<PawnIoCheckResult.NewerAvailable>(result);
        Assert.Equal("2.2.0", newer.PinnedTag);
        Assert.Equal("2.3.0", newer.LatestTag);
        Assert.Equal("https://github.com/namazso/PawnIO.Setup/releases/tag/2.3.0", newer.ReleaseUrl);
    }

    [Fact]
    public async Task CheckAsync_returns_Failed_when_fetcher_throws()
    {
        var checker = new PawnIoVersionChecker(
            "2.2.0",
            _ => Task.FromException<string>(new HttpRequestException("network down")));

        var result = await checker.CheckAsync();

        var failed = Assert.IsType<PawnIoCheckResult.Failed>(result);
        Assert.Contains("network down", failed.Message);
    }

    [Fact]
    public async Task CheckAsync_returns_Failed_when_upstream_tag_is_empty()
    {
        var checker = new PawnIoVersionChecker("2.2.0", _ => Task.FromResult(""));

        var result = await checker.CheckAsync();

        Assert.IsType<PawnIoCheckResult.Failed>(result);
    }
}
