namespace GDPRScanner.Domain.Entities.PrivacyPolicies;

// Stores content retrieved from an identified privacy-policy page.
public class PrivacyPolicy
{
    // Links this content to the observation that identified the policy.
    public Guid ObservationId { get; init; }

    // Stores the final page address after redirects.
    public string FinalUrl { get; init; } = string.Empty;

    public string? PageTitle { get; init; }

    // Contains the visible text extracted from the page.
    public string Text { get; init; } = string.Empty;

    // Records when the content was retrieved, not the policy's publication date.
    public DateTimeOffset RetrievedAtUtc { get; init; }
        = DateTimeOffset.UtcNow;

    // Holds the results of analyzing the policy content for specific categories.
    public IReadOnlyCollection<PrivacyPolicyAnalysisObservation>
        AnalysisObservations
    { get; set; } =
            Array.Empty<PrivacyPolicyAnalysisObservation>();
}