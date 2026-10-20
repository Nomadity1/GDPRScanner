using GDPRScanner.Application.Services.Scanning;
using GDPRScanner.Application.Models.Scanning;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Domain.Entities;
using GDPRScanner.Shared.Enums;
using Moq;
using Xunit;

namespace GDPRScanner.Application.Tests.Scanning;

public class ScanServiceTests
{
    private readonly Mock<IScanStateStore> _scanStateStoreMock;
    private readonly Mock<IScanQueue> _scanQueueMock;
 
    private readonly ScanService _scanService;

    public ScanServiceTests()
    {
        _scanStateStoreMock = new Mock<IScanStateStore>();
        _scanQueueMock = new Mock<IScanQueue>();

        _scanService = new ScanService(
            _scanStateStoreMock.Object,
            _scanQueueMock.Object);
    }

    // Test valid URL (valid URL will create ScanId)
    [Fact]
    public async Task StartScanAsync_ValidUrl_ReturnsScanId()
    {
        // Arrange
        var url = "https://example.com";

        // Act
        var result = await _scanService.StartScanAsync(url);

        // Assert
        Assert.NotEqual(Guid.Empty, result.ScanId);
    }

    // Test empty URL (empty URL will throw ArgumentException)
    [Fact]
    public async Task StartScanAsync_EmptyUrl_ThrowsArgumentException()
    {
        // Arrange
        var url = "";

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(
            () => _scanService.StartScanAsync(url));
    }

    // Test Invalid URL (invalid URL will throw ArgumentException)
    [Fact]
    public async Task StartScanAsync_InvalidUrl_ThrowsArgumentException()
    {
        // Arrange
        var url = "not-a-url";

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(
            () => _scanService.StartScanAsync(url));
    }

    // Test unsupported protocol (not HTTP or HTTPS)
    [Fact]
    public async Task StartScanAsync_UnsupportedProtocol_ThrowsArgumentException()
    {
        // Arrange
        var url = "ftp://example.com";

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(
            () => _scanService.StartScanAsync(url));
    }

    // Test if valid URL returns "Queued" status
    [Fact]
    public async Task StartScanAsync_ValidUrl_ReturnsQueuedStatus()
    {
        // Arrange
        var url = "https://example.com";

        // Act
        var result = await _scanService.StartScanAsync(url);

        // Assert
        Assert.Equal(ScanStatus.Queued, result.Status);
    }

    // Test if valid URL enqueues a scan job
    [Fact]
    public async Task StartScanAsync_ValidUrl_EnqueuesScanJob()
    {
        // Arrange
        var url = "https://example.com";

        // Act
        await _scanService.StartScanAsync(url);

        // Assert
        _scanQueueMock.Verify(
            x => x.EnqueueAsync(
                It.Is<ScanJob>(job => job.Url == url),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }
}