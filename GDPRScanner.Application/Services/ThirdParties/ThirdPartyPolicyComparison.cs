using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Enums.PrivacyPolicies;
using System.Text.RegularExpressions;

namespace GDPRScanner.Application.Services.ThirdParties;

public static class ThirdPartyPolicyComparison
{
    public sealed record Reference(string Status, string? Excerpt = null, string? SourceUrl = null);

    private static readonly Regex GeneralRecipients = Pattern(
        @"tredjepartsleverantör\w*|kategorier\s+av\s+mottagare|third[-\s]+party\s+(?:service\s+)?providers?|categories\s+of\s+recipients");

    private static readonly Dictionary<string, Regex> RecipientCategories = new(StringComparer.Ordinal)
    {
        ["Analytics"] = Pattern(@"analysleverantör\w*|leverantör\w*\s+av\s+(?:webb)?analys|(?:web\s+)?analytics\s+(?:service\s+)?(?:providers?|partners?)"),
        ["Video"] = Pattern(@"videoleverantör\w*|leverantör\w*\s+av\s+video\w*|video\s+(?:hosting\s+|service\s+)?providers?")
    };

    public static Reference Compare(PrivacyPolicyResult? policy, string serviceName, string? serviceCategory)
    {
        if (policy?.Observation.RetrievalStatus != PolicyRetrievalStatus.Succeeded ||
            policy.Content is not { } content || string.IsNullOrWhiteSpace(content.Text))
        {
            return new("Unavailable");
        }

        var service = Pattern(Regex.Escape(serviceName).Replace(@"\ ", @"\s+"));
        var match = service.Match(content.Text);
        if (match.Success)
            return new("ServiceMentioned", Excerpt(content.Text, match), content.FinalUrl);

        if (serviceCategory is not null && RecipientCategories.TryGetValue(serviceCategory, out var category))
        {
            match = category.Match(content.Text);
            if (match.Success)
                return new("CategoryMentioned", Excerpt(content.Text, match), content.FinalUrl);
        }

        match = GeneralRecipients.Match(content.Text);
        return match.Success
            ? new("GeneralRecipientsMentioned", Excerpt(content.Text, match), content.FinalUrl)
            : new("NoReference", SourceUrl: content.FinalUrl);
    }

    private static Regex Pattern(string terms) =>
        new($@"\b(?:{terms})\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static string Excerpt(string text, Match match)
    {
        var start = Math.Max(0, match.Index - 80);
        var end = Math.Min(text.Length, match.Index + match.Length + 100);
        var lineStart = text.LastIndexOf('\n', match.Index);
        var lineEnd = text.IndexOf('\n', match.Index + match.Length);
        start = Math.Max(start, lineStart + 1);
        if (lineEnd >= 0)
            end = Math.Min(end, lineEnd);
        return text[start..end].Trim();
    }
}
