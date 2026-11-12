using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Enums.Findings;

namespace GDPRScanner.Application.Rules.Consent;

public sealed class CookiesWithoutSecureRule : IConsentAnalysisRule
{
    public string RuleId => "CONSENT-COOKIE-003";

    public IEnumerable<Finding> Evaluate(ConsentAnalysisInput input)
    {
        // Use the page actually loaded before consent, since redirects can change the scheme.
        if (!Uri.TryCreate(input.BeforePageUrl, UriKind.Absolute, out var pageUrl) ||
            pageUrl.Scheme != Uri.UriSchemeHttps)
        {
            yield break;
        }

        foreach (var cookie in input.BeforeCookies.Where(cookie => !cookie.Secure))
        {
            yield return new Finding(
                RuleId,
                FindingType.PotentialIssue,
                "Cookie without the Secure attribute",
                $"The cookie '{cookie.Name}' ({cookie.Domain}) was observed before consent " +
                "without the Secure attribute. This attribute tells browsers to send the " +
                "cookie only over secure connections. Check whether it should be enabled for this cookie.",
                [cookie.Id]);
        }
    }
}
