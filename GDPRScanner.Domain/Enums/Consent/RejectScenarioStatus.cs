namespace GDPRScanner.Domain.Enums.Consent;

// Describes the outcome of attempting the Reject scenario.
public enum RejectScenarioStatus
{
    NotAttempted,
    ControlMissing, // No banner or direct Reject-control was found.
    InteractionFailed, // The Reject interaction was attempted but failed to complete.
    ObservationFailed, // The Reject interaction completed but the observation of its effects failed.
    Completed, // The Reject interaction completed and the observation of its effects succeeded.
    SettingsUnsupported // The Reject interaction completed but the settings flow was not supported by the banner.
}