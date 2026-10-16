using GDPRScanner.Domain.Enums;
using GDPRScanner.Infrastructure.Scanning;
using Microsoft.Extensions.Logging;

namespace GDPRScanner.Infrastructure.Tests;

public class ConsentScannerTests
{
    [Fact]
    public async Task ScanAsync_ShouldDetectBannerAndAcceptRejectControls()
    {
        // Arrange: serve a known page without using an external website.
        await using var server = new PolicyTestServer();

        using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
        var scanner = new ConsentScanner(
            loggerFactory.CreateLogger<ConsentScanner>(),
            server.IsAllowedAsync);

        var scanId = Guid.NewGuid();
        var url = $"{server.Origin}/consent";

        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(30));

        // Act: detect the banner and controls.
        var result = await scanner.ScanAsync(
            scanId,
            url,
            timeout.Token);

        // Assert: the observation belongs to the requested scan and page.
        Assert.Equal(scanId, result.Observation.ScanId);
        Assert.Equal(url, result.Observation.SourcePageUrl);

        Assert.Equal(
            ConsentDetectionStatus.Detected,
            result.Observation.DetectionStatus);

        Assert.True(result.Observation.AcceptControlDetected);
        Assert.True(result.Observation.RejectControlDetected);

        Assert.False(string.IsNullOrWhiteSpace(result.AcceptSelector));
        Assert.False(string.IsNullOrWhiteSpace(result.RejectSelector));

        Assert.Null(result.Observation.ErrorMessage);
    }
}