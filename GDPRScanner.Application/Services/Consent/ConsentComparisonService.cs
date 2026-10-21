using GDPRScanner.Application.Models;

namespace GDPRScanner.Application.Services.Consent;

// Compares Before consent, Reject and Accept observations
// Cookie identity: name + normalized domain + path
// Network identity: full request URL + resource type
// Differences describe the observations collected during the scenarios
// They do not prove that a request was blocked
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