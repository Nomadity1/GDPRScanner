using GDPRScanner.Application.Analysis;
using GDPRScanner.Application.Services.PrivacyPolicy;

using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.PrivacyPolicies;

using GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;
using GDPRScanner.Infrastructure.Tests.TestSupport;

using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Tests.PrivacyPolicy;

/// <summary>
/// Verifies real PDF retrieval over a controlled local server, including policy landing pages,
/// redirects, Unicode text, unreadable PDFs and the existing URL safety checks.
/// No automated test depends on an external website.
/// </summary>
public class PrivacyPolicyPdfTests
{
    private static byte[] Fixture(string name) => File.ReadAllBytes(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
    private static PrivacyPolicyFetcher Fetcher(PolicyTestServer server) =>
        new(Playwright.CreateAsync, server.IsAllowedAsync);

    [Theory]
    [InlineData("application/pdf")]
    [InlineData("Application/PDF; charset=binary")]
    public async Task Fetch_DirectPdf_UsesContentTypeAndExtractsAllPages(string contentType)
    {
        await using var server = new PolicyTestServer();
        // No .pdf suffix: format detection must use the response MIME type.
        server.BinaryPages["/privacy"] = (Fixture("text-policy.pdf"), contentType, 200);
        var id = Guid.NewGuid();
        var result = await Fetcher(server).FetchAsync(id, server.Origin + "/privacy");
        Assert.Equal(id, result.ObservationId);
        Assert.Equal(server.Origin + "/privacy", result.FinalUrl);
        Assert.Equal("Kontrollerad integritetspolicy", result.PageTitle);
        Assert.Contains("Integritetspolicy", result.Text);
        Assert.Contains("rättigheter", result.Text);
        Assert.Contains("radering", result.Text);
        Assert.Contains("dataskydd@example.com", result.Text);
        Assert.DoesNotContain("%PDF", result.Text);
    }

    [Fact]
    public async Task Fetch_RedirectToPdf_PreservesFinalDocumentUrl()
    {
        await using var server = new PolicyTestServer();
        server.RedirectPages["/redirect-document"] = "/privacy.pdf";
        server.BinaryPages["/privacy.pdf"] = (Fixture("text-policy.pdf"), "application/pdf", 200);
        var result = await Fetcher(server).FetchAsync(Guid.NewGuid(), server.Origin + "/redirect-document");
        Assert.Equal(server.Origin + "/privacy.pdf", result.FinalUrl);
        Assert.Contains("Dina rättigheter", result.Text);
    }

    [Fact]
    public async Task Fetch_HtmlLandingPage_FollowsItsPolicyPdfInsteadOfAnalyzingNavigationText()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/landing"] = """
            <html><body><nav>LANDING_NAVIGATION_ONLY</nav><h1>Integritetspolicy</h1>
            <a href="/privacy.pdf">Öppna integritetspolicy</a>
            <a href="/privacy.pdf">Ladda ner</a></body></html>
            """;
        server.BinaryPages["/privacy.pdf"] = (Fixture("text-policy.pdf"), "application/pdf", 200);
        var result = await Fetcher(server).FetchAsync(Guid.NewGuid(), server.Origin + "/landing");
        Assert.Equal(server.Origin + "/privacy.pdf", result.FinalUrl);
        Assert.Contains("radering", result.Text);
        Assert.DoesNotContain("LANDING_NAVIGATION_ONLY", result.Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Fetch_SubstantialHtmlPolicy_KeepsHtmlDespiteSupplementaryPdfLinks(bool english)
    {
        await using var server = new PolicyTestServer();
        var content = english
            ? "We are the data controller. The legal basis for processing is explained for each purpose. Your rights include the right to access and rectification. "
            : "Vi är personuppgiftsansvarig. Rättslig grund för behandlingen beskrivs för varje ändamål. Dina rättigheter omfattar tillgång och rättelse. ";
        server.HtmlPages["/policy"] = $"""
            <html><body><h1>Integritetspolicy / Privacy policy</h1>
            <p>{string.Concat(Enumerable.Repeat(content, 5))}</p>
            <a href="/privacy-one.pdf">Privacy policy PDF</a>
            <a href="/privacy-two.pdf">Privacy policy PDF</a></body></html>
            """;

        var result = await Fetcher(server).FetchAsync(Guid.NewGuid(), server.Origin + "/policy");

        Assert.Equal(server.Origin + "/policy", result.FinalUrl);
        Assert.Contains(content, result.Text);
        Assert.DoesNotContain(server.ReceivedPaths, path => path.EndsWith(".pdf"));
    }

    [Fact]
    public async Task Fetch_LongLandingPageWithoutPolicyTopics_StillFollowsPdf()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/landing"] = $"""
            <html><body><p>{new string('x', 600)}</p>
            <a href="/privacy.pdf">Privacy policy PDF</a></body></html>
            """;
        server.BinaryPages["/privacy.pdf"] = (Fixture("text-policy.pdf"), "application/pdf", 200);

        var result = await Fetcher(server).FetchAsync(Guid.NewGuid(), server.Origin + "/landing");

        Assert.Equal(server.Origin + "/privacy.pdf", result.FinalUrl);
    }

    [Theory]
    [InlineData("image-policy.pdf", "OCR")]
    [InlineData("malformed.pdf", "could not be read")]
    public async Task Fetch_UnreadablePdf_ReturnsRetrievalFailure(string file, string expectedMessage)
    {
        await using var server = new PolicyTestServer();
        var bytes = file == "malformed.pdf" ? System.Text.Encoding.ASCII.GetBytes("%PDF-1.7\ninvalid") : Fixture(file);
        server.BinaryPages["/privacy.pdf"] = (bytes, "application/pdf", 200);
        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            Fetcher(server).FetchAsync(Guid.NewGuid(), server.Origin + "/privacy.pdf"));
        Assert.Contains(expectedMessage, error.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Fetch_BlockedPdfLinkOrRedirect_DoesNotRequestDestination(bool redirect)
    {
        await using var source = new PolicyTestServer();
        await using var blocked = new PolicyTestServer();
        var target = blocked.Origin + "/private-policy.pdf";
        if (redirect) source.RedirectPages["/privacy.pdf"] = target;
        else source.HtmlPages["/landing"] = $"<html><body><a href='{target}'>Privacy policy PDF</a></body></html>";
        await Assert.ThrowsAsync<HttpRequestException>(() => Fetcher(source).FetchAsync(
            Guid.NewGuid(), source.Origin + (redirect ? "/privacy.pdf" : "/landing")));
        Assert.Empty(blocked.ReceivedPaths);
    }

    [Fact]
    public async Task Fetch_HttpFailure_DoesNotReturnPdfAsSuccessfulPolicy()
    {
        await using var server = new PolicyTestServer();
        server.BinaryPages["/privacy.pdf"] = (Fixture("text-policy.pdf"), "application/pdf", 503);
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            Fetcher(server).FetchAsync(Guid.NewGuid(), server.Origin + "/privacy.pdf"));
    }

    [Fact]
    public async Task Fetch_PdfFlowsIntoExistingAnalyzerWithoutFormatSpecificChanges()
    {
        await using var server = new PolicyTestServer();
        server.BinaryPages["/privacy.pdf"] = (Fixture("text-policy.pdf"), "application/pdf", 200);
        var id = Guid.NewGuid();
        var observation = new PrivacyPolicyObservation(PolicyDetectionStatus.Found, true, server.Origin + "/privacy.pdf")
        { ScanId = id, SourcePageUrl = server.Origin };
        var context = new ScanAnalysisContext { ScanId = id };
        var service = new PrivacyPolicyService(new PrivacyPolicyLocator(), Fetcher(server), new PrivacyPolicyAnalyzer());
        await service.ProcessAsync(context, observation);
        Assert.Equal(PolicyRetrievalStatus.Succeeded, observation.RetrievalStatus);
        Assert.NotNull(context.PolicyContent);
        Assert.Contains("radering", context.PolicyContent.Text);
        Assert.Contains(context.PolicyContent.AnalysisObservations, item =>
            item.Category == PrivacyPolicyAnalysisCategory.RetentionPeriod && item.Status == PrivacyPolicyAnalysisStatus.Found);
    }

    [Fact]
    public async Task Fetch_AmbiguousPdfLinks_DoesNotPickAnArbitraryPolicy()
    {
        await using var server = new PolicyTestServer();
        server.HtmlPages["/landing"] = "<html><body><a href='/privacy-one.pdf'>Privacy policy</a><a href='/privacy-two.pdf'>Privacy policy</a></body></html>";
        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            Fetcher(server).FetchAsync(Guid.NewGuid(), server.Origin + "/landing"));
        Assert.Contains("Multiple policy PDFs", error.Message);
    }
}

