using GDPRScanner.Infrastructure.Tests.TestSupport;
using GDPRScanner.Infrastructure.Scanning.Consent;
using GDPRScanner.Domain.Enums.Consent;
using Microsoft.Extensions.Logging;

namespace GDPRScanner.Infrastructure.Tests.Consent;

public class ConsentScannerTests
{
    [Theory]
    [InlineData("/consent")]
    [InlineData("/consent-english")]
    public async Task ScanAsync_ShouldDetectBannerAndAcceptRejectControls(
        string path)
    {
        // Arrange: serve a known page without using an external website.
        await using var server = new PolicyTestServer();

        using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
        var scanner = new ConsentScanner(
            loggerFactory.CreateLogger<ConsentScanner>(),
            server.IsAllowedAsync);

        var scanId = Guid.NewGuid();
        var url = $"{server.Origin}{path}";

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

    [Fact]
    public async Task ScanAsync_ShouldReturnNotDetected_WhenNoBannerExists()
    {
        // Arrange: this page contains a contact link but no consent banner.
        await using var server = new PolicyTestServer();

        var scanner = new ConsentScanner(
            Microsoft.Extensions.Logging.Abstractions
                .NullLogger<ConsentScanner>.Instance,
            server.IsAllowedAsync);

        var scanId = Guid.NewGuid();
        var url = $"{server.Origin}/missing";

        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(30));

        // Act
        var result = await scanner.ScanAsync(
            scanId,
            url,
            timeout.Token);

        // Assert: an empty search is different from a detection failure.
        Assert.Equal(
            ConsentDetectionStatus.NotDetected,
            result.Observation.DetectionStatus);

        Assert.Equal(scanId, result.Observation.ScanId);
        Assert.Equal(url, result.Observation.SourcePageUrl);
        Assert.False(result.Observation.AcceptControlDetected);
        Assert.False(result.Observation.RejectControlDetected);
        Assert.Null(result.AcceptSelector);
        Assert.Null(result.RejectSelector);
        Assert.Null(result.Observation.ErrorMessage);
    }
}