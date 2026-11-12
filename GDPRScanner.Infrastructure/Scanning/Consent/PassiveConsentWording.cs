using System.Text.RegularExpressions;

namespace GDPRScanner.Infrastructure.Scanning.Consent;

internal static partial class PassiveConsentWording
{
    private const string SwedishSite = @"(?:(?:denna|vår|den här) )?(?:webbplats(?:en)?|webbsida[n]?|sajt(?:en)?|sida[n]?)";
    private const string SwedishBrowsing =
        @"(?:fortsätt(?:er|a)(?: (?:att )?(?:använda|surfa på|besöka) " + SwedishSite + @")?" +
        @"|fortsatt (?:användning(?: av " + SwedishSite + @")?|surfning))";
    private const string SwedishCookieUse = @"(?:detta|cookies|kakor|vår användning av (?:cookies|kakor))";
    private const string SwedishDecision =
        @"(?:(?:godkänner|accepterar)(?: " + SwedishCookieUse + @")?|samtycker(?: till " + SwedishCookieUse + @")?)";

    private const string EnglishSite = @"(?:(?:this|our|the) )?(?:website|web site|site|page)";
    private const string EnglishBrowsing =
        @"continu(?:e|ing)(?: (?:to )?(?:use|using|browse|browsing)(?: " + EnglishSite + @")?)?";
    private const string EnglishCookieUse = @"(?:(?:our|the) use of )?cookies";
    private const string EnglishDecision =
        @"(?:accept(?: " + EnglishCookieUse + @")?|(?:agree|consent)(?: to " + EnglishCookieUse + @")?)";

    // Match an explicit relation between browsing and consent inside a sentence.
    // Anchoring both ends avoids matching a fragment that belongs to a denial or unrelated condition.
    [GeneratedRegex(@"\A(?:" +
        @"(?:om du|genom(?: att)?) " + SwedishBrowsing + @"[,:]? " +
        @"(?:(?:kommer vi att anta|antar vi|utgår vi från) att du " + SwedishDecision +
        @"|(?:godkänner|accepterar) du(?: " + SwedishCookieUse + @")?|samtycker du(?: till " + SwedishCookieUse +
        @")?|anses du ha samtyckt(?: till " + SwedishCookieUse + @")?)" +
        @"|du " + SwedishDecision + @" genom (?:att )?" + SwedishBrowsing +
        @")[.!?;]?\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Swedish();

    [GeneratedRegex(@"\A(?:" +
        @"(?:by " + EnglishBrowsing + @"|if you " + EnglishBrowsing + @"|by using " + EnglishSite + @")[,:]? " +
        @"(?:you " + EnglishDecision + @"|we (?:will )?assume (?:that )?you " + EnglishDecision + @")" +
        @"|(?:we (?:will )?assume (?:that )?)?you " + EnglishDecision + @" by " + EnglishBrowsing +
        @"|continued (?:use|browsing)(?: of " + EnglishSite + @")? (?:constitutes|implies|means) " +
        @"(?:consent(?: to " + EnglishCookieUse + @")?|acceptance(?: of " + EnglishCookieUse + @")?)" +
        @")[.!?;]?\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex English();

    [GeneratedRegex(@"(?<=[.!?;])\s+|\r?\n[ \t]*\r?\n")]
    private static partial Regex SentenceBoundary();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    internal static string? Find(string bannerText)
    {
        foreach (var part in SentenceBoundary().Split(bannerText))
        {
            var sentence = Whitespace().Replace(part, " ").Trim();
            if (Swedish().IsMatch(sentence) || English().IsMatch(sentence))
                return sentence;
        }

        return null;
    }
}
