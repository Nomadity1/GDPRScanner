using System.Text.RegularExpressions;

namespace GDPRScanner.Infrastructure.Scanning.Consent;

internal static class ConsentActionLabels
{
    private const string ContinueWithoutConsentTerms =
        @"fortsätt utan (att acceptera|samtycke)|continue without (accepting|consent)";

    private const string RejectTerms =
        @"(reject|decline|deny)( all)?( cookies)?|no thanks|do not (accept|consent)|" +
        @"(necessary|essential)( cookies)? only|(allow|use) (necessary|essential)( cookies)? only|" +
        @"(avvisa|neka|avböj)( alla)?( cookies| kakor)?|nej tack|jag (avstår|nekar)|" +
        @"((tillåt|använd) )?endast nödvändiga( cookies| kakor)?|" +
        @"nej,\s*jag godkänner bara nödvändiga (cookies|kakor)|" +
        ContinueWithoutConsentTerms;

    private const string SaveTerms =
        @"spara( (val|mina val|inställningar|och stäng|utan att acceptera))?|" +
        @"bekräfta (val|mina val)|(tillåt|godkänn|acceptera) valda|tillåt urval|" +
        @"save( (choices|my choices|selection|settings|preferences|and close|without accepting))?|" +
        @"confirm (choices|my choices)|allow (selection|selected)|accept selected";

    internal static readonly Regex Accept = ButtonName(
        @"(accept|allow)( all)?( cookies)?|agree|i (agree|accept)|yes,\s*i accept|" +
        @"give consent|continue with all|" +
        @"(acceptera|godkänn|tillåt)( alla)?( cookies| kakor)?|fortsätt med alla|" +
        @"jag (accepterar|godkänner|samtycker|ger mitt samtycke)|ja,\s*jag accepterar|" +
        @"ja,\s*jag godkänner alla (cookies|kakor)|samtycker|ge samtycke|" +
        @"samtyck( till (alla|cookies|kakor))?");

    internal static readonly Regex Reject = ButtonName(RejectTerms);

    // A link can be an explicit refusal when its name describes continuing without consent.
    internal static readonly Regex ContinueWithoutConsent = ButtonName(ContinueWithoutConsentTerms);

    internal static readonly Regex OpenSettings = ButtonName(
        @"mina val|fler val|inställningar|cookieinställningar|preferenser|" +
        @"hantera (cookies|samtycke|val)|anpassa( inställningar| cookies)?|ändra inställningar|" +
        @"välj (cookies|vilka cookies)|visa inställningar|" +
        @"my choices|more options|settings|cookie settings|consent settings|(cookie )?preferences|" +
        @"manage (cookies|consent|choices|preferences)|customi[sz]e( settings)?|" +
        @"change settings|choose cookies|show settings");

    internal static readonly Regex SaveSelection = ButtonName(SaveTerms);
    internal static readonly Regex CookiebotSaveOrReject = ButtonName(SaveTerms + "|" + RejectTerms);

    // Playwright receives the regex as a JavaScript pattern for accessible names.
    private static Regex ButtonName(string alternatives) =>
        new(@"^\s*(?:" + alternatives + @")\s*[.!]?\s*$", RegexOptions.IgnoreCase);
}
