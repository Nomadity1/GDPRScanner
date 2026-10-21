namespace GDPRScanner.Domain.Enums.Consent
{
    // 
    public enum AcceptScenarioStatus
    {
        NotAttempted, // Accept interaction did not start
        ControlMissing, // Accept interaction attempted but no control was found to interact with
        InteractionFailed, // Accept interaction attempted but failed to complete
        ObservationFailed, // Accept interaction completed but failed to observe effects
        Completed, // Accept interaction completed and succeed to observe effects
        SettingsUnsupported // Accept interaction completed but settings flow was not supported by the banner
    }
}
