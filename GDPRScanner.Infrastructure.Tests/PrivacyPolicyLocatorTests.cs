using GDPRScanner.Application.Models;
using GDPRScanner.Domain.Enums;
using GDPRScanner.Infrastructure.Scanning;

namespace GDPRScanner.Infrastructure.Tests.Scanning;

public class PrivacyPolicyLocatorTests
{
    private readonly PrivacyPolicyLocator _locator = new();

    // Tests if a privacy policy link in "candidates" is identified
    //      when in Swedish
    [Fact]
    public void Locate_ShouldFindSwedishPrivacyPolicyLink()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        var sourcePageUrl =
            "https://example.com";

        var candidates = new List<PrivacyPolicyLinkCandidate>
        {
            new()
            {
                Href = "/integritetspolicy",
                LinkText = "Integritetspolicy"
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
            "https://example.com/integritetspolicy",
            result.PolicyUrl);

        Assert.Equal(
            "Integritetspolicy",
            result.MatchedLinkText);

        Assert.Equal(
            scanId,
            result.ScanId);

        Assert.Equal(
            sourcePageUrl,
            result.SourcePageUrl);
    }

    // Tests if a privacy policy link in "candidates" is identified
    //      when in English
    [Fact]
    public void Locate_ShouldFindEnglishPrivacyPolicyLink()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        var sourcePageUrl =
            "https://example.com";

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
            scanId,
            result.ScanId);

        Assert.Equal(
            sourcePageUrl,
            result.SourcePageUrl);
    }

    // Tests if a relative privacy policy link in "candidates"
    //      is resolved correctly
    [Fact]
    public void Locate_ShouldResolveRelativePolicyUrl()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        var sourcePageUrl =
            "https://example.com/about/contact";

        var candidates = new List<PrivacyPolicyLinkCandidate>
        {
            new()
            {
                Href = "../privacy-policy",
                LinkText = "Privacy Policy"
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
            //"https://example.com/about/../privacy-policy",
            result.PolicyUrl);
    }

    // Tests if an absolute privacy policy link in "candidates"
    //      is kept as is
    [Fact]
    public void Locate_ShouldKeepAbsolutePolicyUrl()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        var sourcePageUrl =
            "https://example.com";

        var candidates = new List<PrivacyPolicyLinkCandidate>
        {
            new()
            {
                Href = "https://privacy.example.org/policy",
                LinkText = "Privacy Policy"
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
            "https://privacy.example.org/policy",
            result.PolicyUrl);
    }

    // Tests if multiple privacy policy links in "candidates"
    //      that resolve to the same URL are deduplicated
    [Fact]
    public void Locate_ShouldDeduplicateSamePolicyUrl()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        var sourcePageUrl =
            "https://example.com";

        var candidates = new List<PrivacyPolicyLinkCandidate>
        {
            new()
            {
                Href = "/privacy-policy",
                LinkText = "Privacy Policy"
            },
            new()
            {
                Href = "/privacy-policy#top",
                LinkText = "Privacy Policy"
            },
            new()
            {
                Href = "https://example.com/privacy-policy/",
                LinkText = "Privacy Policy"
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

    // Tests if multiple privacy policy links in "candidates"
    //      exist and the best candidate is selected
    [Fact]
    public void Locate_ShouldSelectBestCandidate_WhenSeveralPrivacyLinksExist()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        var sourcePageUrl =
            "https://example.com";

        var candidates = new List<PrivacyPolicyLinkCandidate>
        {
            new()
            {
                Href = "/privacy",
                LinkText = "Privacy"
            },
            new()
            {
                Href = "/data-protection",
                LinkText = "Data protection"
            },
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

    // Tests if no privacy policy link exists in "candidates"
    [Fact]
    public void Locate_ShouldReturnNotDetected_WhenNoPrivacyPolicyLinkExists()
    {
        // Arrange
        var scanId = Guid.NewGuid();

        var sourcePageUrl =
            "https://example.com";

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
            },
            new()
            {
                Href = "/products",
                LinkText = "Products"
            }
        };

        // Act
        var result = _locator.Locate(
            scanId,
            sourcePageUrl,
            candidates);

        // Assert
        Assert.Equal(
            PolicyDetectionStatus.NotDetected,
            result.DetectionStatus);

        Assert.Null(result.PolicyUrl);

        Assert.Null(result.MatchedLinkText);

        Assert.Equal(
            scanId,
            result.ScanId);

        Assert.Equal(
            sourcePageUrl,
            result.SourcePageUrl);
    }
}
    
    
//    // Tests the PrivacyPolicyLocator method class to ensure it correctly identifies
//    //      a privacy policy link when it exists among the candidates.
//    [Fact]
//    public void Locate_ShouldReturnFound_WhenPrivacyPolicyLinkExists() 
//    {
//        // Arrange
//        var scanId = Guid.NewGuid();

//        var sourcePageUrl = "https://example.com";

//        var candidates = new List<PrivacyPolicyLinkCandidate>
//        {
//            new()
//            {
//                Href = "/privacy-policy",
//                LinkText = "Privacy Policy"
//            }
//        };

//        // Act
//        var result = _locator.Locate(
//            scanId,
//            sourcePageUrl,
//            candidates);

//        // Assert
//        Assert.Equal(scanId, result.ScanId);

//        Assert.Equal(
//            PolicyDetectionStatus.Found,
//            result.DetectionStatus);

//        Assert.Equal(
//            "https://example.com/privacy-policy",
//            result.PolicyUrl);

//        Assert.Equal(
//            "Privacy Policy",
//            result.MatchedLinkText);

//        Assert.Equal(
//            sourcePageUrl,
//            result.SourcePageUrl);

//        Assert.Equal(
//            PolicyRetrievalStatus.NotAttempted,
//            result.RetrievalStatus);

//        Assert.Null(result.ErrorMessage);
//    }

//    // Tests the PrivacyPolicyLocator method class to ensure it correctly identifies 
//    //      when no privacy policy link exists among the candidates.
//    [Fact]
//    public void Locate_ShouldReturnNotDetected_WhenNoPrivacyPolicyLinkExists()
//    {
//        // Arrange
//        var scanId = Guid.NewGuid();

//        var sourcePageUrl = "https://example.com";

//        var candidates = new List<PrivacyPolicyLinkCandidate>
//        {
//            new()
//            {
//                Href = "/about",
//                LinkText = "About us"
//            },
//            new()
//            {
//                Href = "/contact",
//                LinkText = "Contact"
//            }
//        };

//        // Act
//        var result = _locator.Locate(
//            scanId,
//            sourcePageUrl,
//            candidates);

//        // Assert
//        Assert.Equal(scanId, result.ScanId);

//        Assert.Equal(
//            PolicyDetectionStatus.NotDetected,
//            result.DetectionStatus);

//        Assert.Null(result.PolicyUrl);

//        Assert.Null(result.MatchedLinkText);

//        Assert.Equal(
//            sourcePageUrl,
//            result.SourcePageUrl);

//        Assert.Equal(
//            PolicyRetrievalStatus.NotAttempted,
//            result.RetrievalStatus);

//        Assert.Null(result.ErrorMessage);
//    }

//    // Tests the PrivacyPolicyLocator method class to ensure it correctly handles
//    //      an invalid source page URL.
//    [Fact]
//    public void Locate_ShouldReturnCouldNotCheck_WhenSourcePageUrlIsInvalid()
//    {
//        // Arrange
//        var scanId = Guid.NewGuid();

//        var invalidSourcePageUrl =
//            "this-is-not-a-valid-url";

//        var candidates = new List<PrivacyPolicyLinkCandidate>
//        {
//            new()
//            {
//                Href = "/privacy-policy",
//                LinkText = "Privacy Policy"
//            }
//        };

//        // Act
//        var result = _locator.Locate(
//            scanId,
//            invalidSourcePageUrl,
//            candidates);

//        // Assert
//        Assert.Equal(scanId, result.ScanId);

//        Assert.Equal(
//            PolicyDetectionStatus.CouldNotCheck,
//            result.DetectionStatus);

//        Assert.Null(result.PolicyUrl);

//        Assert.Null(result.MatchedLinkText);

//        Assert.Equal(
//            invalidSourcePageUrl,
//            result.SourcePageUrl);

//        Assert.Equal(
//            PolicyRetrievalStatus.NotAttempted,
//            result.RetrievalStatus);

//        Assert.False(
//            string.IsNullOrWhiteSpace(result.ErrorMessage));
//    }

//    // Tests the PrivacyPolicyLocator method class to ensure it correctly selects
//    //      the best privacy policy candidate
//    [Fact]
//    public void Locate_ShouldSelectBestPrivacyPolicyCandidate_WhenSeveralCandidatesExist()
//    {
//        // Arrange
//        var scanId = Guid.NewGuid();

//        var sourcePageUrl = "https://example.com";

//        var candidates = new List<PrivacyPolicyLinkCandidate>
//    {
//        new()
//        {
//            Href = "/privacy",
//            LinkText = "Privacy"
//        },
//        new()
//        {
//            Href = "/privacy-policy",
//            LinkText = "Privacy Policy"
//        },
//        new()
//        {
//            Href = "/about",
//            LinkText = "About us"
//        }
//    };

//        // Act
//        var result = _locator.Locate(
//            scanId,
//            sourcePageUrl,
//            candidates);

//        // Assert
//        Assert.Equal(
//            PolicyDetectionStatus.Found,
//            result.DetectionStatus);

//        Assert.Equal(
//            "https://example.com/privacy-policy",
//            result.PolicyUrl);

//        Assert.Equal(
//            "Privacy Policy",
//            result.MatchedLinkText);
//    }
//}