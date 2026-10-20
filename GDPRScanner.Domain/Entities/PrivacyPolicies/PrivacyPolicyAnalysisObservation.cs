using GDPRScanner.Domain.Enums.PrivacyPolicies;

namespace GDPRScanner.Domain.Entities.PrivacyPolicies;

/// <summary>
/// Represents the result of analysing one privacy-policy category.
/// It records what was observed and the evidence supporting it.
/// </summary>
public sealed class PrivacyPolicyAnalysisObservation
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid PolicyObservationId { get; init; }

    public PrivacyPolicyAnalysisCategory Category { get; init; }

    public PrivacyPolicyAnalysisStatus Status { get; init; }

    public string? EvidenceText { get; init; }

    public int? EvidenceStartIndex { get; init; }

    public int? EvidenceLength { get; init; }
}