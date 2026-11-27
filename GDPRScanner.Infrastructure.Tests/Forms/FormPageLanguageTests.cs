using GDPRScanner.Infrastructure.Scanning.Forms;

namespace GDPRScanner.Infrastructure.Tests.Forms;

public sealed class FormPageLanguageTests
{
    [Theory]
    [InlineData("https://example.com/en/home", "English")]
    [InlineData("https://example.com/EN-us/home", "English")]
    [InlineData("https://example.com/sv/kontakt", "Swedish")]
    [InlineData("https://example.com/se/kontakt", "Swedish")]
    [InlineData("https://example.com/contact?lang=sv-SE", "Swedish")]
    [InlineData("https://example.com/home?locale=en_GB", "English")]
    [InlineData("https://en.example.com/home", "Unspecified")]
    [InlineData("https://example.com/newsletter", "Unspecified")]
    [InlineData("https://example.com/enquiry", "Unspecified")]
    [InlineData("https://example.com/en-home", "Unspecified")]
    [InlineData("https://example.com/english-guide", "Unspecified")]
    public void LanguageMarkersUseWholeSegmentsOrExplicitParameters(string url, string language) =>
        Assert.Equal(language, FormPageLanguages.FromUrl(new Uri(url)).ToString());

    [Fact]
    public void HreflangOrInheritedPageLanguageHandlesUnmarkedLinks()
    {
        Assert.Equal(FormPageLanguage.English, FormPageLanguages.Resolve(new Uri("https://example.com/translated"), "en-GB", FormPageLanguage.Swedish));
        Assert.Equal(FormPageLanguage.Swedish, FormPageLanguages.Resolve(new Uri("https://example.com/contact"), null, FormPageLanguage.Swedish));
        Assert.Equal(FormPageLanguage.English, FormPageLanguages.Resolve(new Uri("https://example.com/en/home"), "sv", FormPageLanguage.Swedish));
    }
}
