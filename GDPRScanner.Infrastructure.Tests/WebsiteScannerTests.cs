using GDPRScanner.Application.Abstractions;
using GDPRScanner.Application.Models;
using GDPRScanner.Domain.Entities;
using GDPRScanner.Domain.Enums;
using GDPRScanner.Infrastructure.Scanning;
using GDPRScanner.Infrastructure.Security;
using Microsoft.Playwright;
using Moq;

namespace GDPRScanner.Infrastructure.Tests.Scanning;

public class WebsiteScannerTests
{
    [Fact]
    public async Task ScanAsync_ShouldRejectInternalTarget()
    {
        // Arrange
        var scanner =
            new WebsiteScanner(
                new Mock<IPrivacyPolicyLocator>().Object);

        var internalUrl =
            "http://127.0.0.1";

        // Act
        var exception =
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => scanner.ScanAsync(internalUrl));

        // Assert
        Assert.Equal(
            "The target URL is not allowed.",
            exception.Message);
    }
}
