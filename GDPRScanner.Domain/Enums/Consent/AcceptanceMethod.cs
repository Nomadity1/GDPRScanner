namespace GDPRScanner.Domain.Enums.Consent
{
    // Identifies how acceptance was performed
    // None = no acceptance action has been completed
    public enum AcceptanceMethod
    {
        None,
        DirectControl,
        SettingsFlow // Uses bannersettings to accept all non-essential cookies, or equivalent
    }
}
