namespace GDPRScanner.Domain.Enums.Consent;

// Describes the outcome of attempting the Reject scenario.
public enum RejectScenarioStatus
{
    NotAttempted,
    ControlMissing,
    InteractionFailed,
    ObservationFailed,
    Completed
}