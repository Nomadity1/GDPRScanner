namespace GDPRScanner.Shared.DTOs.PrivacyPolicy;

// Represents privacy-policy information returned to the frontend.
public class PrivacyPolicyDto
{
    public Guid ScanId { get; init; }

    // The page on which the policy link was searched for.
    public string SourcePageUrl { get; init; } = string.Empty;

    // Found, NotDetected or CouldNotCheck.
    public string DetectionStatus { get; init; } = string.Empty;

    // The detected policy link, even if content retrieval failed.
    public string? PolicyUrl { get; init; }

    // The final policy address after redirects, when available.
    public string? FinalUrl { get; init; }

    public string? PageTitle { get; init; }

    // NotAttempted, Succeeded or Failed.
    public string RetrievalStatus { get; init; } = string.Empty;

    // A user-friendly explanation when a check or retrieval failed.
    public string? ErrorMessage { get; init; }

    public IReadOnlyCollection<PrivacyPolicyAnalysisObservationDto>
        Analysis { get; init; } = Array.Empty<PrivacyPolicyAnalysisObservationDto>();
}
