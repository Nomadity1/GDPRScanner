using Microsoft.Playwright;
using GDPRScanner.Infrastructure.Scanning;
using GDPRScanner.Application.Abstractions;
using Moq;

namespace GDPRScanner.Infrastructure.Tests.Scanning;

public class WebsiteScannerTests
{
    private readonly Mock<IPrivacyPolicyLocator> _privacyPolicyLocatorMock;

    public WebsiteScannerTests()
    {
        _privacyPolicyLocatorMock = new Mock<IPrivacyPolicyLocator>();
    }

    // Tests when the navigation fails due to an unreachable URL and expects an exception
    [Fact]
    public async Task ScanAsync_ShouldFail_WhenNavigationFails()
    {
        // Arrange
        var scanner = new WebsiteScanner(_privacyPolicyLocatorMock.Object);

        var unreachableUrl =
            "https://this-domain-should-not-exist-123456789.example";

        // Act
        var exception = await Record.ExceptionAsync(
            () => scanner.ScanAsync(unreachableUrl));

        // Assert
        Assert.NotNull(exception);

        // Debug information
        Console.WriteLine(
            $"Exception type: {exception.GetType().FullName}");

        Console.WriteLine(
            $"Exception message: {exception.Message}");
    }
}