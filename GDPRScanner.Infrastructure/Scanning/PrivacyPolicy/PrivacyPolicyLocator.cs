using GDPRScanner.Infrastructure.Scanning;
using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Application.Models.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;

namespace GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;

// Class deciding whether the webpage content is of relevance
public class PrivacyPolicyLocator : IPrivacyPolicyLocator
{
    // Field defining most relevant terms
    private static readonly string[] StrongTerms =
        {
            "integritetspolicy",
            "personuppgiftspolicy",
            "dataskyddspolicy",
            "privacy policy",
            "privacy notice"
        };

    // Field defining other relevant terms
    private static readonly string[] SupportingTerms =
        {
            "integritetsskyddspolicy",
            "integritetsinformation",
            "integritetsmeddelande",
            "behandling av personuppgifter",
            "dataskydd",
            "personuppgifter",
            "data protection",
            "data privacy",
            "privacy",
            "data protection policy"
        };

    // Method to locate the privacy policy link from candidates (provided by WebsiteScanner) 
    public PrivacyPolicyObservation Locate(
        Guid scanId,
        string sourcePageUrl,
        IReadOnlyCollection<PrivacyPolicyLinkCandidate> candidates)
    {
        if (!Uri.TryCreate(
            sourcePageUrl,
            UriKind.Absolute,
            out var baseUri))
        {
            return new PrivacyPolicyObservation( // Creates observation
                PolicyDetectionStatus.CouldNotCheck,
                searchCompleted: false,
                errorMessage: "The source page URL is invalid.")
            {
                ScanId = scanId,
                SourcePageUrl = sourcePageUrl
            };
        }

        var matchingCandidates = candidates
            .Select(candidate => new
            {
                Candidate = candidate,
                PolicyUri = ResolveUrl(
                    baseUri,
                    candidate.Href)
            })
            .Where(x => x.PolicyUri != null)
            .Select(x => new
            {
                x.Candidate,
                PolicyUri = x.PolicyUri!,
                Score = GetScore(
                    x.Candidate,
                    x.PolicyUri!)
            })
            .Where(x => x.Score > 0)
            .GroupBy(x => NormalizeUrl(x.PolicyUri))
            .Select(group => group
                .OrderByDescending(x => x.Score)
                .ThenBy(
                    x => x.Candidate.LinkText,
                    StringComparer.OrdinalIgnoreCase)
                .First())
            .OrderByDescending(x => x.Score)
            .ThenBy(
                x => NormalizeUrl(x.PolicyUri),
                StringComparer.OrdinalIgnoreCase)
            .ToList();

        var selected = matchingCandidates.FirstOrDefault();

        if (selected == null)
        {
            return new PrivacyPolicyObservation(
                PolicyDetectionStatus.NotDetected, 
                searchCompleted: true)
            {
                ScanId = scanId,
                SourcePageUrl = sourcePageUrl,
            };
        }

        return new PrivacyPolicyObservation(
            PolicyDetectionStatus.Found, 
            searchCompleted: true, 
            policyUrl: NormalizeUrl(selected.PolicyUri))
        {
            MatchedLinkText = selected.Candidate.LinkText,
            ScanId = scanId,
            SourcePageUrl = sourcePageUrl,
        };
    }

    private static Uri? ResolveUrl(
        Uri baseUri,
        string href)
    {
        if (string.IsNullOrWhiteSpace(href))
            return null;

        if (!Uri.TryCreate(
            baseUri,
            href,
            out var resolvedUri))
        {
            return null;
        }

        if (resolvedUri.Scheme != Uri.UriSchemeHttp &&
            resolvedUri.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        return resolvedUri;
    }

    private static int GetScore(
        PrivacyPolicyLinkCandidate candidate,
        Uri policyUri)
    {
        var linkText = candidate.LinkText.Trim();
        var href = candidate.Href.Trim();

        // Strong match in visible link text
        if (linkText.Equals(
            "Integritetspolicy",
            StringComparison.OrdinalIgnoreCase))
        {
            return 100;
        }

        if (linkText.Equals(
            "Privacy Policy",
            StringComparison.OrdinalIgnoreCase))
        {
            return 100;
        }

        if (linkText.Equals(
            "Privacy Notice",
            StringComparison.OrdinalIgnoreCase))
        {
            return 100;
        }

        // Strong phrase in visible link text
        if (ContainsTerm(linkText, StrongTerms))
        {
            return 90;
        }

        // Strong match in href
        if (ContainsPrivacyPath(href))
        {
            return 80;
        }

        // Supporting terms in visible link text
        if (ContainsTerm(linkText, SupportingTerms))
        {
            return 50;
        }

        return 0;
    }

    private static bool ContainsTerm(
        string value,
        IEnumerable<string> terms)
    {
        return terms.Any(term =>
            value.Contains(
                term,
                StringComparison.OrdinalIgnoreCase));
    }

    private static bool ContainsPrivacyPath(string href)
    {
        return href.Contains(
                   "privacy",
                   StringComparison.OrdinalIgnoreCase)
               ||
               href.Contains(
                   "integritet",
                   StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeUrl(Uri uri)
    {
        var builder = new UriBuilder(uri)
        {
            Fragment = string.Empty
        };

        return builder.Uri.AbsoluteUri.TrimEnd('/');

    }
}
