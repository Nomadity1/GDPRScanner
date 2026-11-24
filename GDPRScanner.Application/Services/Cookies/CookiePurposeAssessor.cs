using System.Text.RegularExpressions;
using GDPRScanner.Application.Services.Network;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Network;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.Cookies;

namespace GDPRScanner.Application.Services.Cookies;

public static partial class CookiePurposeAssessor
{
    // Match the documented names exactly. The category describes the preference stored by the cookie.
    private static readonly Dictionary<string, string> WordPressConsentCategories = new(StringComparer.Ordinal)
    {
        ["wp_consent_functional"] = "functional",
        ["wp_consent_preferences"] = "preferences",
        ["wp_consent_statistics"] = "statistics",
        ["wp_consent_statistics-anonymous"] = "statistics-anonymous",
        ["wp_consent_marketing"] = "marketing"
    };

    private static readonly Dictionary<string, string> ConsentCookieReasons = new(StringComparer.Ordinal)
    {
        ["cmplz_functional"] = ComplianzReason,
        ["cmplz_preferences"] = ComplianzReason,
        ["cmplz_statistics"] = ComplianzReason,
        ["cmplz_marketing"] = ComplianzReason,
        ["OptanonConsent"] = "This name matches OneTrust’s cookie for storing the visitor’s consent settings.",
        ["OptanonAlertBoxClosed"] = "This name matches OneTrust’s cookie for remembering an interaction with the cookie banner."
    };

    private const string WordPressSource = "https://wordpress.org/plugins/wp-consent-api/";
    private const string ComplianzReason = "This name matches a Complianz cookie that stores the visitor’s consent choice for a category.";

    private const string SquarespaceSource = "https://support.squarespace.com/hc/en-us/articles/360001264507-The-cookies-Squarespace-uses";
    private const string RecaptchaSource = "https://developers.google.com/recaptcha/docs/faq#does-recaptcha-use-cookies";

    private static readonly CookiePurposeAssessment Unknown = new(
        "unknown", "manualReview", "Purpose unknown · Manual review",
        "The scanner could not identify this cookie’s purpose. Check what it does and whether it is needed for a feature the visitor requested.",
        ReasonCode: "unknown");

    public static IReadOnlyDictionary<Guid, CookiePurposeAssessment> Assess(
        IReadOnlyCollection<CookieObservation> cookies,
        IReadOnlyCollection<NetworkRequestObservation> requests,
        ConsentState scenario,
        IReadOnlyCollection<NetworkRequestObservation>? baselineRequests = null)
    {
        if (cookies.Count == 0)
            return new Dictionary<Guid, CookiePurposeAssessment>();

        var analyticsObserved = false;
        var cookiebotObserved = false;
        var squarespaceObserved = false;
        // Analytics and Cookiebot evidence must come from the current measurement.
        foreach (var request in requests)
        {
            if (request.ConsentState != scenario ||
                !Uri.TryCreate(request.RequestUrl, UriKind.Absolute, out var url) ||
                (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps))
                continue;

            analyticsObserved |= NetworkRequestPurposeAssessor.IsAnalyticsCollection(url);
            cookiebotObserved |= NetworkRequestPurposeAssessor.IsCookiebotScript(url);
            squarespaceObserved |= IsSquarespaceResource(url);
        }

        // Platform resources often load before the banner choice and are not fetched again afterward.
        squarespaceObserved |= baselineRequests?.Any(IsSquarespaceBaselineRequest) == true;

        var assessments = new Dictionary<Guid, CookiePurposeAssessment>(cookies.Count);
        foreach (var cookie in cookies)
        {
            var assessment = AssessCookie(cookie, scenario, analyticsObserved, cookiebotObserved, squarespaceObserved);
            if (assessment.Kind == "manualReview" && cookie.ConsentState == scenario)
            {
                var hint = OpenCookieDatabase.Snapshot.Find(cookie.Name, cookie.Domain);
                if (hint is not null)
                {
                    assessment = assessment with
                    {
                        Label = assessment.Purpose == "unknown" ? "Possible purpose · Manual review" : assessment.Label,
                        Reason = assessment.Reason == Unknown.Reason
                            ? "The registry suggests a purpose. Verify how this cookie is used on this website and whether that use requires consent."
                            : assessment.Reason,
                        ReasonCode = assessment.Reason == Unknown.Reason ? "registryHint" : assessment.ReasonCode,
                        CatalogHint = hint
                    };
                }
            }

            assessments[cookie.Id] = assessment;
        }
        return assessments;
    }

    private static CookiePurposeAssessment AssessCookie(
        CookieObservation cookie, ConsentState scenario, bool analyticsObserved, bool cookiebotObserved, bool squarespaceObserved)
    {
        if (cookie.ConsentState != scenario)
            return Unknown;

        if (cookie.Name == "_GRECAPTCHA" && IsRecaptchaCookie(cookie))
            return new("security", "manualReview", "Likely bot protection · Manual review",
                "Google documents this cookie for reCAPTCHA risk analysis. Check when reCAPTCHA runs and whether it protects a feature the visitor requested.",
                SourceUrl: RecaptchaSource, ReasonCode: "recaptchaRiskAnalysis");

        if (cookie.PartyType != CookiePartyType.FirstParty)
            return Unknown;

        // Squarespace documents these two names with slightly different casing from some sites.
        if (cookie.Name.Equals("ss_performancecookiesAllowed", StringComparison.OrdinalIgnoreCase) ||
            cookie.Name.Equals("ss_marketingcookiesAllowed", StringComparison.OrdinalIgnoreCase))
        {
            const string reason = "This name matches a Squarespace cookie for remembering the visitor’s cookie preference.";
            if (squarespaceObserved && scenario is (ConsentState.Accepted or ConsentState.Rejected))
                return new("consentManagement", "savesChoice", "Likely saves the visitor’s choice",
                    reason + " The scanner saw Squarespace resources during the scan and observed this cookie after the choice.",
                    SourceUrl: SquarespaceSource, ReasonCode: "squarespaceChoice");

            return new("consentManagement", "manualReview", "Possible consent preference · Manual review",
                reason + " Confirm how it is used on this website.", SourceUrl: SquarespaceSource, ReasonCode: "squarespacePreference");
        }

        if (squarespaceObserved && cookie.ExpiresAtUtc is null &&
            cookie.Name.Equals("crumb", StringComparison.OrdinalIgnoreCase))
            return new("security", "manualReview", "Likely request protection · Manual review",
                "Squarespace documents this session cookie as protection against forged requests. The scanner saw Squarespace resources during the scan. Check which feature uses it.",
                SourceUrl: SquarespaceSource, ReasonCode: "squarespaceRequestProtection");

        if (WordPressConsentCategories.TryGetValue(cookie.Name, out var consentCategory))
        {
            const string basis = "The name matches a WP Consent API cookie, and it belongs to this website’s domain.";
            return scenario is ConsentState.Accepted or ConsentState.Rejected
                ? new("consentManagement", "savesChoice", "Likely consent preference",
                    basis + " The scanner observed it after the visitor chose.",
                    SourceUrl: WordPressSource, ConsentCategory: consentCategory, ReasonCode: "wordpressChoice")
                : new("consentManagement", "manualReview", "Possible consent preference · Manual review",
                    basis + " The scanner observed it before the visitor chose. Confirm its role on this website.",
                    SourceUrl: WordPressSource, ConsentCategory: consentCategory, ReasonCode: "wordpressBeforeChoice");
        }

        if (ConsentCookieReasons.TryGetValue(cookie.Name, out var consentReason))
        {
            return scenario is ConsentState.Accepted or ConsentState.Rejected
                ? new("consentManagement", "savesChoice", "Likely consent-related",
                    consentReason + " The scanner observed it after the consent choice.", ReasonCode: "consentPatternAfterChoice")
                : Unknown with { Reason = consentReason + " Confirm its role on this website.", ReasonCode = "consentPatternUnconfirmed" };
        }

        if (cookie.Name == "CookieConsent" && cookiebotObserved)
            return new("consentManagement", "savesChoice", "Likely manages consent",
                "This name matches Cookiebot’s consent cookie, and the scanner also saw the Cookiebot banner script in this measurement.",
                ReasonCode: "cookiebotScript");

        if (cookie.Name != "_ga" && !AnalyticsSessionName().IsMatch(cookie.Name))
            return Unknown;

        if (!analyticsObserved)
            return Unknown with
            {
                Reason = "This name matches a documented Google Analytics cookie. This measurement contains no matching collection request. Confirm what set the cookie and how it is used.",
                ReasonCode = "analyticsNoRequest"
            };

        const string analyticsReason = "This name matches a documented Google Analytics cookie, and the scanner saw an Analytics collection request in the same measurement.";
        return scenario is ConsentState.BeforeConsent or ConsentState.Rejected
            ? new("analytics", "possibleIssue", "Possible issue", analyticsReason + " Check whether Analytics starts before the visitor agrees.", ReasonCode: "analyticsWithoutConsent")
            : new("analytics", "observed", "Likely used for analytics", analyticsReason, ReasonCode: "analyticsObserved");
    }

    private static bool IsRecaptchaCookie(CookieObservation cookie)
    {
        var domain = cookie.Domain.TrimStart('.').ToLowerInvariant();
        return (domain is "www.google.com" or "google.com" or "www.recaptcha.net" or "recaptcha.net") &&
            (cookie.Path == "/recaptcha" || cookie.Path.StartsWith("/recaptcha/", StringComparison.Ordinal));
    }

    private static bool IsSquarespaceBaselineRequest(NetworkRequestObservation request) =>
        request.ConsentState == ConsentState.BeforeConsent &&
        Uri.TryCreate(request.RequestUrl, UriKind.Absolute, out var url) &&
        (url.Scheme is "https" or "http") &&
        IsSquarespaceResource(url);

    private static bool IsSquarespaceResource(Uri url) =>
        (url.Host is "assets.squarespace.com" or "static1.squarespace.com") ||
        url.Host.EndsWith(".squarespace-cdn.com", StringComparison.Ordinal);

    [GeneratedRegex(@"\A_ga_[A-Z0-9]{10}\z", RegexOptions.CultureInvariant)]
    private static partial Regex AnalyticsSessionName();
}
