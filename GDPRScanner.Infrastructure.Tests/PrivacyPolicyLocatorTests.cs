using GDPRScanner.Application.Models;
using GDPRScanner.Domain.Enums;
using GDPRScanner.Infrastructure.Scanning;

namespace GDPRScanner.Infrastructure.Tests.Scanning;

public class PrivacyPolicyLocatorTests
{
    private readonly PrivacyPolicyLocator _locator = new();

    // Tests the PrivacyPolicyLocator method class to ensure it correctly identifies
    //      a privacy policy link when it exists among the candidates.
    [Fact]
    public void Locate_ShouldReturnFound_WhenPrivacyPolicyLinkExists() 
    {
        // Arrange
        var scanId = Guid.NewGuid();

        var sourcePageUrl = "https://example.com";

        var candidates = new List<PrivacyPolicyLinkCandidate>
        {
            new()
            {
                Href = "/privacy-policy",
                LinkText = "Privacy Policy"
            }
        };

        // Act
        var result = _locator.Locate(
            scanId,
            sourcePageUrl,
            candidates);

        // Assert
        Assert.Equal(scanId, result.ScanId);

        Assert.Equal(
            PolicyDetectionStatus.Found,
            result.DetectionStatus);

        Assert.Equal(
            "https://example.com/privacy-policy",
            result.PolicyUrl);

        Assert.Equal(
            "Privacy Policy",
            result.MatchedLinkText);

        Assert.Equal(
            sourcePageUrl,
            result.SourcePageUrl);

        Assert.Equal(
            PolicyRetrievalStatus.NotAttempted,
            result.RetrievalStatus);

        Assert.Null(result.ErrorMessage);
    }

    // Tests the PrivacyPolicyLocator method class to ensure it correctly identifies 
    //      when no privacy policy link exists among the candidates.
    [Fact]
    public void Locate_ShouldReturnNotDetected_WhenNoPrivacyPolicyLinkExists()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        var sourcePageUrl = "https://example.com";

        var candidates = new List<PrivacyPolicyLinkCandidate>
        {
            new()
            {
                Href = "/about",
                LinkText = "About us"
            },
            new()
            {
                Href = "/contact",
                LinkText = "Contact"
            }
        };

        // Act
        var result = _locator.Locate(
            scanId,
            sourcePageUrl,
            candidates);

        // Assert
        Assert.Equal(scanId, result.ScanId);

        Assert.Equal(
            PolicyDetectionStatus.NotDetected,
            result.DetectionStatus);

        Assert.Null(result.PolicyUrl);

        Assert.Null(result.MatchedLinkText);

        Assert.Equal(
            sourcePageUrl,
            result.SourcePageUrl);

        Assert.Equal(
            PolicyRetrievalStatus.NotAttempted,
            result.RetrievalStatus);

        Assert.Null(result.ErrorMessage);
    }

    // Tests the PrivacyPolicyLocator method class to ensure it correctly handles
    //      an invalid source page URL.
    [Fact]
    public void Locate_ShouldReturnCouldNotCheck_WhenSourcePageUrlIsInvalid()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        var invalidSourcePageUrl =
            "this-is-not-a-valid-url";

        var candidates = new List<PrivacyPolicyLinkCandidate>
        {
            new()
            {
                Href = "/privacy-policy",
                LinkText = "Privacy Policy"
            }
        };

        // Act
        var result = _locator.Locate(
            scanId,
            invalidSourcePageUrl,
            candidates);

        // Assert
        Assert.Equal(scanId, result.ScanId);

        Assert.Equal(
            PolicyDetectionStatus.CouldNotCheck,
            result.DetectionStatus);

        Assert.Null(result.PolicyUrl);

        Assert.Null(result.MatchedLinkText);

        Assert.Equal(
            invalidSourcePageUrl,
            result.SourcePageUrl);

        Assert.Equal(
            PolicyRetrievalStatus.NotAttempted,
            result.RetrievalStatus);

        Assert.False(
            string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    // Tests the PrivacyPolicyLocator method class to ensure it correctly selects
    //      the best privacy policy candidate
    [Fact]
    public void Locate_ShouldSelectBestPrivacyPolicyCandidate_WhenSeveralCandidatesExist()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        var sourcePageUrl = "https://example.com";

        var candidates = new List<PrivacyPolicyLinkCandidate>
    {
        new()
        {
            Href = "/privacy",
            LinkText = "Privacy"
        },
        new()
        {
            Href = "/privacy-policy",
            LinkText = "Privacy Policy"
        },
        new()
        {
            Href = "/about",
            LinkText = "About us"
        }
    };

        // Act
        var result = _locator.Locate(
            scanId,
            sourcePageUrl,
            candidates);

        // Assert
        Assert.Equal(
            PolicyDetectionStatus.Found,
            result.DetectionStatus);

        Assert.Equal(
            "https://example.com/privacy-policy",
            result.PolicyUrl);

        Assert.Equal(
            "Privacy Policy",
            result.MatchedLinkText);
    }
}