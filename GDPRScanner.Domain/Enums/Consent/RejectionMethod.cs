namespace GDPRScanner.Domain.Enums.Consent;

/// <summary>
/// Identifies how rejection was performed.
/// None means no rejection action has been completed.
/// </summary>
public enum RejectionMethod
{
    None,
    DirectControl,
    SettingsFlow // Uses bannersettings to reject all non-essential cookies, or equivalent.
}