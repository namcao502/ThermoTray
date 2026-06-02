using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography;

namespace TempOverlay;

internal sealed record PawnIoInstallResult(bool Success, string Message, int? ExitCode)
{
    internal static PawnIoInstallResult Succeeded(int? exitCode) =>
        new(true, "PawnIO installer finished.", exitCode);

    internal static PawnIoInstallResult Failed(string message, int? exitCode = null) =>
        new(false, message, exitCode);
}

internal sealed class PawnIoInstaller
{
    internal static readonly Uri OfficialInstallerUri =
        new("https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe");

    internal const string ExpectedSha256 =
        "1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032";

    internal const string ExpectedSignerThumbprint =
        "F380DCC9F706E2756A5047B832FFE719E1BC35F5";

    internal const string FallbackUrl = "https://pawnio.eu/";

    private static readonly HttpClient HttpClient = new() { Timeout = TimeSpan.FromMinutes(2) };

    private readonly Uri _installerUri;
    private readonly string _expectedSha256;
    private readonly string _tempRoot;
    private readonly Func<Uri, string, CancellationToken, Task> _downloadFileAsync;
    private readonly Func<string, bool> _verifySignature;
    private readonly Func<string, CancellationToken, Task<int>> _runInstallerAsync;

    public PawnIoInstaller()
        : this(
            OfficialInstallerUri,
            ExpectedSha256,
            Path.Combine(Path.GetTempPath(), "TempOverlay"),
            DownloadFileAsync,
            HasExpectedSigner,
            RunInstallerAsync)
    {
    }

    internal PawnIoInstaller(
        Uri installerUri,
        string expectedSha256,
        string tempRoot,
        Func<Uri, string, CancellationToken, Task> downloadFileAsync,
        Func<string, bool> verifySignature,
        Func<string, CancellationToken, Task<int>> runInstallerAsync)
    {
        _installerUri = installerUri;
        _expectedSha256 = expectedSha256;
        _tempRoot = tempRoot;
        _downloadFileAsync = downloadFileAsync;
        _verifySignature = verifySignature;
        _runInstallerAsync = runInstallerAsync;
    }

    internal async Task<PawnIoInstallResult> InstallAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            Directory.CreateDirectory(_tempRoot);

            var installerPath = Path.Combine(_tempRoot, "PawnIO_setup_2.2.0.exe");
            if (!File.Exists(installerPath) || !MatchesExpectedHash(installerPath))
                installerPath = await DownloadVerifiedInstallerAsync(installerPath, cancellationToken);

            if (!_verifySignature(installerPath))
                return PawnIoInstallResult.Failed("PawnIO installer signature did not match the expected signer.");

            AppLogger.Info("Running PawnIO installer.");
            var exitCode = await _runInstallerAsync(installerPath, cancellationToken);
            AppLogger.Info($"PawnIO installer exited with code {exitCode}.");
            return exitCode is 0 or 3010
                ? PawnIoInstallResult.Succeeded(exitCode)
                : PawnIoInstallResult.Failed($"PawnIO installer exited with code {exitCode}.", exitCode);
        }
        catch (OperationCanceledException)
        {
            return PawnIoInstallResult.Failed("PawnIO install was cancelled.");
        }
        catch (Exception ex)
        {
            AppLogger.Error($"PawnIO install failed: {ex.Message}");
            return PawnIoInstallResult.Failed($"Could not install PawnIO: {ex.Message}");
        }
    }

    private async Task<string> DownloadVerifiedInstallerAsync(string installerPath, CancellationToken cancellationToken)
    {
        var downloadPath = installerPath + ".download";
        if (File.Exists(downloadPath))
            File.Delete(downloadPath);

        AppLogger.Info($"Downloading PawnIO installer from {_installerUri}.");
        await _downloadFileAsync(_installerUri, downloadPath, cancellationToken);

        if (!MatchesExpectedHash(downloadPath))
        {
            File.Delete(downloadPath);
            throw new InvalidOperationException("Downloaded PawnIO installer checksum did not match the expected value.");
        }

        File.Move(downloadPath, installerPath, overwrite: true);
        AppLogger.Info("PawnIO installer checksum verified.");
        return installerPath;
    }

    private bool MatchesExpectedHash(string path)
    {
        using var stream = File.OpenRead(path);
        var actual = Convert.ToHexString(SHA256.HashData(stream));
        return string.Equals(actual, _expectedSha256, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task DownloadFileAsync(Uri uri, string path, CancellationToken cancellationToken)
    {
        using var response = await HttpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var remote = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var local = File.Create(path);
        await remote.CopyToAsync(local, cancellationToken);
    }

    private static async Task<int> RunInstallerAsync(string installerPath, CancellationToken cancellationToken)
    {
        using var process = Process.Start(new ProcessStartInfo(installerPath) { UseShellExecute = true });
        if (process == null)
            return -1;

        await process.WaitForExitAsync(cancellationToken);
        return process.ExitCode;
    }

    private static bool HasExpectedSigner(string path)
    {
        try
        {
            using var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
            return string.Equals(cert.Thumbprint, ExpectedSignerThumbprint, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            AppLogger.Error($"PawnIO signature check failed: {ex.Message}");
            return false;
        }
    }
}
