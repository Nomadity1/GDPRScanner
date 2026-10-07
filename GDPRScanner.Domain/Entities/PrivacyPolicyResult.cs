namespace GDPRScanner.Domain.Entities;

// Keeps the observation and optional retrieved content together.
public class PrivacyPolicyResult
{
    public required PrivacyPolicyObservation Observation { get; init; }

    public PrivacyPolicy? Content { get; init; }
}
