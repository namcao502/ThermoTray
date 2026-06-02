using System.Security.Cryptography;
using System.Text;

namespace TempOverlay.Tests;

public class PawnIoInstallerTests
{
    [Fact]
    public async Task InstallAsync_runs_installer_after_verified_download()
    {
        using var temp = new TempDirectory();
        var payload = Encoding.UTF8.GetBytes("pawnio");
        var expectedHash = Convert.ToHexString(SHA256.HashData(payload));
        var ranInstaller = false;

        var installer = new PawnIoInstaller(
            installerUri: new Uri("https://example.test/PawnIO_setup.exe"),
            expectedSha256: expectedHash,
            tempRoot: temp.Path,
            downloadFileAsync: (_, path, cancellationToken) => File.WriteAllBytesAsync(path, payload, cancellationToken),
            verifySignature: _ => true,
            runInstallerAsync: (path, _) =>
            {
                ranInstaller = File.Exists(path);
                return Task.FromResult(0);
            });

        var result = await installer.InstallAsync();

        Assert.True(result.Success);
        Assert.True(ranInstaller);
    }

    [Fact]
    public async Task InstallAsync_rejects_download_when_checksum_does_not_match()
    {
        using var temp = new TempDirectory();
        var ranInstaller = false;

        var installer = new PawnIoInstaller(
            installerUri: new Uri("https://example.test/PawnIO_setup.exe"),
            expectedSha256: new string('0', 64),
            tempRoot: temp.Path,
            downloadFileAsync: (_, path, cancellationToken) => File.WriteAllTextAsync(path, "tampered", cancellationToken),
            verifySignature: _ => true,
            runInstallerAsync: (_, _) =>
            {
                ranInstaller = true;
                return Task.FromResult(0);
            });

        var result = await installer.InstallAsync();

        Assert.False(result.Success);
        Assert.Contains("checksum", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(ranInstaller);
    }

    [Fact]
    public async Task InstallAsync_rejects_download_when_signature_does_not_match()
    {
        using var temp = new TempDirectory();
        var payload = Encoding.UTF8.GetBytes("pawnio");
        var expectedHash = Convert.ToHexString(SHA256.HashData(payload));
        var ranInstaller = false;

        var installer = new PawnIoInstaller(
            installerUri: new Uri("https://example.test/PawnIO_setup.exe"),
            expectedSha256: expectedHash,
            tempRoot: temp.Path,
            downloadFileAsync: (_, path, cancellationToken) => File.WriteAllBytesAsync(path, payload, cancellationToken),
            verifySignature: _ => false,
            runInstallerAsync: (_, _) =>
            {
                ranInstaller = true;
                return Task.FromResult(0);
            });

        var result = await installer.InstallAsync();

        Assert.False(result.Success);
        Assert.Contains("signature", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(ranInstaller);
    }

    private sealed class TempDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            "TempOverlayTests",
            Guid.NewGuid().ToString("N"));

        public TempDirectory()
        {
            Directory.CreateDirectory(Path);
        }

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
