using GDPRScanner.Infrastructure.Security;

namespace GDPRScanner.Infrastructure.Tests.Security;

public class UrlSafetyValidatorTests
{
    [Theory]
    [InlineData("http://localhost")]
    [InlineData("https://localhost")]
    [InlineData("http://127.0.0.1")]
    [InlineData("https://127.0.0.1")]
    [InlineData("http://[::1]")]
    [InlineData("https://[::1]")]
    public async Task IsAllowed_ShouldRejectLocalDestinations(
        string url)
    {
        // Act
        var result = await UrlSafetyValidator.IsAllowedAsync(url);

        // Assert
        Assert.False(result);
    }


    [Theory]
    [InlineData("http://8.8.8.8")]
    [InlineData("https://8.8.8.8")]
    public async Task IsAllowedAsync_ShouldAllowPublicHttpAndHttpsUrls(
        string url)
    {
        // Act
        var result =
            await UrlSafetyValidator.IsAllowedAsync(url);

        // Assert
        Assert.True(result);
    }


    [Theory]
    [InlineData("ftp://example.com")]
    [InlineData("file:///C:/test.txt")]
    [InlineData("javascript:alert(1)")]
    public async Task IsAllowed_ShouldRejectUnsupportedSchemes(
        string url)
    {
        // Act
        var result = await UrlSafetyValidator.IsAllowedAsync(url);

        // Assert
        Assert.False(result);
    }


    [Theory]
    [InlineData("")]
    [InlineData("not-a-url")]
    [InlineData("example.com")]
    public async Task IsAllowed_ShouldRejectInvalidUrls(
        string url)
    {
        // Act
        var result = await UrlSafetyValidator.IsAllowedAsync(url);

        // Assert
        Assert.False(result);
    }
}