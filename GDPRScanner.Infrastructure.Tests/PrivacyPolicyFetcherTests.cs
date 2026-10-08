using GDPRScanner.Domain.Entities;
using GDPRScanner.Infrastructure.Scanning;
using Xunit;

namespace GDPRScanner.Infrastructure.Tests;

public class PrivacyPolicyFetcherTests
{
    [Fact]
    public async Task FetchAsync_RejectsUnsafeUrl()
    {
        // Arrange
        var fetcher = new PrivacyPolicyFetcher();

        // Act
        var action = () =>
            fetcher.FetchAsync(
                Guid.NewGuid(),
                "http://localhost/private-policy");

        // Assert
        await Assert.ThrowsAsync<InvalidOperationException>(action);
    }

    [Fact]
    public async Task FetchAsync_ThrowsWhenAlreadyCancelled()
    {
        var fetcher = new PrivacyPolicyFetcher();

        using var cancellation =
            new CancellationTokenSource();

        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            fetcher.FetchAsync(
                Guid.NewGuid(),
                "https://example.com/privacy",
                cancellation.Token));
    }
}
