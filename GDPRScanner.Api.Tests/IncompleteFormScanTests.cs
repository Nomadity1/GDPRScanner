using System.Net.Http.Json;
using System.Text.Json;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Models.Scanning;
using GDPRScanner.Domain.Entities.Cookies;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Shared.Enums;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace GDPRScanner.Api.Tests;

public class IncompleteFormScanTests
{
    [Theory]
    [InlineData(FormScanStatus.TimedOut)]
    [InlineData(FormScanStatus.Failed)]
    public async Task WorkerCompletesAndPublishesOtherResultsWhenFormsAreIncomplete(FormScanStatus formStatus)
    {
        var scanner = new Mock<IWebsiteScanner>();
        scanner.Setup(value => value.ScanAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns((Guid id, string url, CancellationToken _) => Task.FromResult(new WebsiteScanResult
            {
                ScanId = id, SourcePageUrl = url, FormStatus = formStatus,
                // Even partial evidence must not trigger completed-form rules.
                FormObservations = [new FormObservation { ScanId = id, SourcePageUrl = url, PrivacyInformationCheckCompleted = true }],
                PrivacyPolicyObservation = new PrivacyPolicyObservation(PolicyDetectionStatus.Found, true, "https://example.com/privacy")
                { ScanId = id, SourcePageUrl = url },
                CookieObservations = [new CookieObservation("baseline", "example.com", "/", true, false, "Lax", null, ConsentState.BeforeConsent)]
            }));
        var fetcher = new Mock<IPrivacyPolicyFetcher>();
        fetcher.Setup(value => value.FetchAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns((Guid id, string url, CancellationToken _) => Task.FromResult(new PrivacyPolicy
            { ObservationId = id, FinalUrl = url, PageTitle = "Privacy Policy", Text = "We process personal data to provide our services." }));
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IWebsiteScanner>();
                services.AddSingleton(scanner.Object);
                services.RemoveAll<IPrivacyPolicyFetcher>();
                services.AddSingleton(fetcher.Object);
            }));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var response = await client.PostAsJsonAsync("/api/scans", new { url = "https://example.com" });
        response.EnsureSuccessStatusCode();
        var started = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = started.GetProperty("scanId").GetGuid();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        JsonElement status;
        do
        {
            status = await client.GetFromJsonAsync<JsonElement>($"/api/scans/{id}/status", deadline.Token);
            if (status.GetProperty("status").GetString() is "Failed" or "Cancelled")
                Assert.Fail(status.ToString());
            if (status.GetProperty("status").GetString() != "Completed") await Task.Delay(20, deadline.Token);
        } while (status.GetProperty("status").GetString() != "Completed");

        var forms = await client.GetFromJsonAsync<JsonElement>($"/api/scans/{id}/forms");
        Assert.Equal(formStatus.ToString(), forms.GetProperty("status").GetString());
        Assert.Empty(forms.GetProperty("findings").EnumerateArray());
        var cookies = await client.GetFromJsonAsync<JsonElement>($"/api/scans/{id}/cookies");
        Assert.Contains("baseline", cookies.ToString());
        var policy = await client.GetFromJsonAsync<JsonElement>($"/api/scans/{id}/privacy-policy");
        Assert.Contains("https://example.com/privacy", policy.ToString());
        Assert.Contains("Succeeded", policy.ToString());
    }
}
