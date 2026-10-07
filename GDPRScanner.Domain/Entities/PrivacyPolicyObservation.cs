using GDPRScanner.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Domain.Entities
{
    public class PrivacyPolicyObservation
    {
        // Give the observation an ID so findings can reference it
        public Guid Id { get; init; } = Guid.NewGuid();
        // The ID of scan 
        public Guid ScanId { get; init; }
        // The webpage on which policy links were searched for
        public string SourcePageUrl { get; init; } = string.Empty;
        public PolicyDetectionStatus DetectionStatus { get; init; }
        // The selected absolute policy URL, if a link was found
        public string? PolicyUrl { get; init; }
        // For example: "Integritetspolicy" or "Privacy policy"
        public string? MatchedLinkText { get; init; }
        // Time stamp in UTC for the observation 
        public DateTimeOffset ObservedAtUtc { get; init; }
            = DateTimeOffset.UtcNow;
        // The status of the retrieval attempt, if any
        public PolicyRetrievalStatus RetrievalStatus { get; set; }
            = PolicyRetrievalStatus.NotAttempted;
        // A readable explanation if detection or retrieval failed
        public string? ErrorMessage { get; set; }
    }
}
