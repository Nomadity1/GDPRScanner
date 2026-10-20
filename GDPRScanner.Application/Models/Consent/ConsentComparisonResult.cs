namespace GDPRScanner.Application.Models.Consent;

public sealed class ConsentComparisonResult
{
    public IReadOnlyCollection<string> CookiesAddedAfterAccept { get; init; }
        = Array.Empty<string>();
    public IReadOnlyCollection<string> CookiesRemovedAfterAccept { get; init; }
        = Array.Empty<string>();
    public IReadOnlyCollection<string> CookiesUnchangedAfterAccept { get; init; }
        = Array.Empty<string>();
    public IReadOnlyCollection<string> RequestsAddedAfterAccept { get; init; }
        = Array.Empty<string>();
    public IReadOnlyCollection<string> RequestsRemovedAfterAccept { get; init; }
        = Array.Empty<string>();
    public int BeforeConsentCookieCount { get; init; }
    public int RejectedCookieCount { get; init; }
    public int AcceptedCookieCount { get; init; }
    public bool AcceptClicked { get; init; }
    public string? AcceptErrorMessage { get; init; }
}
