using System.Text.RegularExpressions;
using GDPRScanner.Application.Services.Domains;
using GDPRScanner.Domain.Enums.Domains;
using GDPRScanner.Infrastructure.Domains;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Infrastructure.Scanning.Forms;

internal sealed record ExternalFormServiceSignal(string? ProviderName, ExternalFormPurpose Purpose, string PurposeSource);

internal static class ExternalFormServiceSignals
{
    private static readonly DomainPartyClassifier Domains = new(new PublicSuffixDomainResolver());
    private static Regex Terms(string pattern) => new(pattern,
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly Regex BookingIntent = Terms(@"\b(?:boka|bokning|bokningsformulär|booking|reservation|reserve)\b|\bbook\s+(?:a\s+|an\s+)?(?:table|appointment|room|visit)\b");
    private static readonly Regex BookingAction = Terms(@"^\s*(?:(?:boka|reservera|book|reserve|schedule)(?:\s|$)|(?:gör|make)\s+(?:en\s+|a\s+)?(?:bokning|booking|reservation)\b|(?:öppna|starta|open|start)\s+(?:vår\s+|din\s+|the\s+|your\s+)?(?:bokning|booking|reservation)\b|(?:onlinebokning|bokning|booking|reservation)\s*$)");
    private static readonly Regex FoodOrderingIntent = Terms(@"\bbeställ(?:a|ning|ningar)?\s+(?:mat|pizza|takeaway|take[ -]away)\b|\bmatbeställning\b|\b(?:order(?:ing)?\s+(?:food|pizza|take[ -]?away)|food\s+order(?:ing)?)\b");
    private static readonly Regex OrderingAction = Terms(@"^\s*(?:beställ\s+(?:nu|här|online|mat|pizza|takeaway)|order\s+(?:now|here|online|food|pizza|take[ -]?away))\b");
    private static readonly Regex PickupAction = Terms(@"^\s*(?:beställ\s+(?:för\s+)?avhämtning|order\s+(?:for\s+)?(?:pick[ -]?up|collection))\b");
    private static readonly Regex Question = Terms(@"[?？]|^\s*(?:kan\s+(?:jag|vi|man)|hur\b|vad\b|varför\b|can\s+(?:i|we|you)|how\b|what\b|why\b)");
    private static readonly Regex ExcludedText = Terms(@"\b(?:avboka|avbokning|cancel|cancellation|privacy|integritetspolicy|personuppgiftspolicy|cookiepolicy|villkor|terms|support|careers|jobba|press)\b");
    private static readonly Regex ExcludedPath = Terms(@"/(?:support|privacy|terms|villkor|cookiepolicy|faq|help|blog|blogg|about|om-oss|careers?|jobs?|jobb|legal|giftcards?|presentkort)(?:/|$)");

    internal static Uri? HttpUrl(string? value, string sourceUrl)
    {
        if (string.IsNullOrWhiteSpace(value) || !Uri.TryCreate(new Uri(sourceUrl), value, out var uri)) return null;
        return uri.Scheme is "http" or "https" ? uri : null;
    }

    internal static ExternalFormServiceSignal? Identify(Uri? uri, string? text, bool embedded = false, bool foodOrderingWidget = false)
    {
        text ??= string.Empty;
        var path = uri is null ? string.Empty : Uri.UnescapeDataString(uri.AbsolutePath);
        if (ExcludedText.IsMatch(text) || ExcludedPath.IsMatch(path)) return null;
        var provider = ExternalFormServiceRegistry.Find(uri);
        if (provider is not null && provider.IsDestination(uri!))
            return new(provider.Name, provider.Purpose, "Destination");
        // A module host is not enough: retain unknown routes instead of inventing a provider.
        if (provider?.RequireDestinationEvidence == true) provider = null;
        if (Question.IsMatch(text)) return null;

        var booking = BookingAction.IsMatch(text);
        // Pickup is not necessarily food ordering (e.g. retail click-and-collect).
        // A food widget's markup supplies the missing context; its URL/provider remain unproven.
        var widgetPickup = foodOrderingWidget && PickupAction.IsMatch(text);
        var ordering = FoodOrderingIntent.IsMatch(text) || widgetPickup;
        if (booking || OrderingAction.IsMatch(text) || PickupAction.IsMatch(text))
            return new(provider?.Name, booking && ordering ? ExternalFormPurpose.Unknown
                : booking ? ExternalFormPurpose.Booking : ordering ? ExternalFormPurpose.Ordering : ExternalFormPurpose.Unknown,
                booking && ordering ? "ConflictingEvidence" : widgetPickup ? "ElementContext" : "ActionText");
        if (embedded && provider is not null)
            return new(provider.Name, provider.Purpose, "EmbeddedProvider");

        var pathText = path.Replace('-', ' ').Replace('_', ' ').Replace('/', ' ');
        var bookingHint = BookingIntent.IsMatch(text);
        if ((embedded && (bookingHint || ordering || BookingIntent.IsMatch(pathText)))
            || (BookingIntent.IsMatch(pathText) && bookingHint))
            return new(provider?.Name, bookingHint && ordering ? ExternalFormPurpose.Unknown
                : ordering ? ExternalFormPurpose.Ordering : ExternalFormPurpose.Booking, "ElementContext");
        if (ordering && (embedded || Regex.IsMatch(path, @"/(?:order|bestall|beställ|takeaway)(?:/|$)", RegexOptions.IgnoreCase)))
            return new(provider?.Name, ExternalFormPurpose.Ordering, "ElementContext");
        return null;
    }

    internal static bool IsExternal(Uri target, string sourceUrl) =>
        Domains.Classify(target.IdnHost, sourceUrl) == DomainPartyType.ThirdParty;
}
