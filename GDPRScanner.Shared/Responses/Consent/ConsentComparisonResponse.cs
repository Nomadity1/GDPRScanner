namespace GDPRScanner.Shared.Responses.Consent
{
    public sealed class ConsentComparisonResponse
    {
        public Guid ScanId { get; init; }

        public bool AcceptClicked { get; init; }

        public string? AcceptErrorMessage { get; init; }

        public int BeforeConsentCookieCount { get; init; }

        public int RejectedCookieCount { get; init; }

        public int AcceptedCookieCount { get; init; }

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
    }
}
