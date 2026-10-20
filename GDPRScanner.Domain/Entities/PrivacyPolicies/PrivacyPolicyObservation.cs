using GDPRScanner.Domain.Enums.PrivacyPolicies;

namespace GDPRScanner.Domain.Entities.PrivacyPolicies
{
    // Class to represent an observation of a privacy policy link on a webpage
    //      sealed = closed for inheritance 
    public sealed class PrivacyPolicyObservation
    {
        // Give the observation an ID so findings can reference it
        public Guid Id { get; init; } = Guid.NewGuid();
        // The ID of scan 
        public Guid ScanId { get; init; }
        // The webpage on which policy links were searched for
        public string SourcePageUrl { get; init; } = string.Empty;
        // The selected absolute policy URL, if a link was found
        public string? PolicyUrl { get; init; }
        // For example: "Integritetspolicy" or "Privacy policy"
        public string? MatchedLinkText { get; init; }
        // Time stamp in UTC for the observation 
        public DateTimeOffset ObservedAtUtc { get; init; }
            = DateTimeOffset.UtcNow;

        // The status of the detection attempt (Found, NotDetected, CouldNotCheck)
        public PolicyDetectionStatus DetectionStatus { get; set; }

        // The status of the retrieval attempt (NotAttempted, Succeeded, Failed)
        public PolicyRetrievalStatus RetrievalStatus { get;  set; }
                    = PolicyRetrievalStatus.NotAttempted;

        // Completion bool to be used by the analysis engine
        public bool SearchCompleted { get; set; }

        // A readable explanation if detection or retrieval failed
        public string? ErrorMessage { get; set; }

        // Constructor to create a new PrivacyPolicyObservation with required properties
        public PrivacyPolicyObservation(
        PolicyDetectionStatus detectionStatus,
        bool searchCompleted,
        string? policyUrl = null,
        PolicyRetrievalStatus retrievalStatus = PolicyRetrievalStatus.NotAttempted,
        string? errorMessage = null)
        {
            DetectionStatus = detectionStatus;
            SearchCompleted = searchCompleted;
            PolicyUrl = policyUrl;
            RetrievalStatus = retrievalStatus;
            ErrorMessage = errorMessage;
        }

    }
}
