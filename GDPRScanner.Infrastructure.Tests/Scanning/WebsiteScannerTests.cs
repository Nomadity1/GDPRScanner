using GDPRScanner.Infrastructure.Scanning;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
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
                () => scanner.ScanAsync(Guid.NewGuid(), internalUrl));

        // Assert
        Assert.Equal(
            "The target URL is not allowed.",
            exception.Message);
    }
}
