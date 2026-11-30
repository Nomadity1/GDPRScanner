using System.Net.Http.Json;
using System.Text.Json;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Application.Models.Scanning;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Shared.Responses.Forms;
using GDPRScanner.Shared.Enums;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace GDPRScanner.Api.Tests;

public sealed class BookingResultTests
{
    [Theory]
    [InlineData(false, ExternalFormPurpose.Booking)]
    [InlineData(true, ExternalFormPurpose.Booking)]
    [InlineData(false, ExternalFormPurpose.Ordering)]
    [InlineData(true, ExternalFormPurpose.Ordering)]
    public async Task WorkerPersistsServiceEvidenceWithoutCountingLinksAsForms(bool embedded, ExternalFormPurpose purpose)
    {
        const string source = "https://example.com/contact";
        var target = purpose == ExternalFormPurpose.Ordering
            ? "https://www.foodora.se/restaurant/s7py/stockholm-pizza" : "https://www.bokadirekt.se/places/test";
        var form = new FormObservation
        {
            SourcePageUrl = source, IsEmbedded = true, FrameUrl = target,
            FieldObservations = [new FormFieldObservation { FieldName = "email", IsRequired = true }]
        };
        var booking = new BookingObservation
        {
            SourcePageUrl = source, SourcePageUrls = [source, "https://example.com/"],
            TargetUrl = target, ProviderName = purpose == ExternalFormPurpose.Ordering ? "Foodora" : "Bokadirekt",
            Purpose = purpose, PurposeSource = "Destination", Label = "Open service", IsExternal = true,
            Kind = embedded ? "Embedded" : "Link",
            ElementTag = embedded ? "iframe" : "a", TargetSource = embedded ? "frame" : "href",
            InspectionStatus = embedded ? "FieldsRead" : "LinkOnly",
            RelatedFormIds = embedded ? [form.FormId] : []
        };
        var scanner = new Mock<IWebsiteScanner>();
        scanner.Setup(value => value.ScanAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns((Guid id, string url, CancellationToken _) => Task.FromResult(new WebsiteScanResult
            {
                ScanId = id, SourcePageUrl = url, BookingObservations = [booking],
                FormObservations = embedded ? [form] : [],
                PrivacyPolicyObservation = new PrivacyPolicyObservation(PolicyDetectionStatus.NotDetected, false, null)
                { ScanId = id, SourcePageUrl = url }
            }));
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IWebsiteScanner>();
                services.AddSingleton(scanner.Object);
            }));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var response = await client.PostAsJsonAsync("/api/scans", new { url = source });
        response.EnsureSuccessStatusCode();
        var start = await response.Content.ReadFromJsonAsync<JsonElement>();
        var scanId = start.GetProperty("scanId").GetGuid();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (true)
        {
            var state = await client.GetFromJsonAsync<JsonElement>($"/api/scans/{scanId}/status", deadline.Token);
            var status = state.GetProperty("status").GetString();
            Assert.DoesNotContain(status, new[] { "Failed", "Cancelled" });
            if (status == "Completed") break;
            await Task.Delay(20, deadline.Token);
        }
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        var result = await client.GetFromJsonAsync<FormObservationResponse>($"/api/scans/{scanId}/forms", options);
        Assert.NotNull(result);
        var observed = Assert.Single(result.BookingObservations);
        Assert.Equal(booking.ProviderName, observed.ProviderName);
        Assert.Equal(purpose, observed.Purpose);
        Assert.Equal("Destination", observed.PurposeSource);
        Assert.Equal(booking.InspectionStatus, observed.InspectionStatus);
        Assert.Equal(booking.RelatedFormIds, observed.RelatedFormIds);
        Assert.Equal(booking.SourcePageUrls, observed.SourcePageUrls);
        Assert.True(observed.IsExternal);
        Assert.Equal(booking.ElementTag, observed.ElementTag);
        Assert.Equal(booking.TargetSource, observed.TargetSource);
        Assert.Equal(embedded ? 1 : 0, result.Observations.Count);
        if (embedded)
        {
            var mapped = Assert.Single(result.Observations);
            Assert.True(mapped.IsEmbedded);
            Assert.Equal(target, mapped.FrameUrl);
            Assert.True(Assert.Single(mapped.FieldObservations).IsRequired);
            Assert.False(mapped.PrivacyInformationCheckCompleted);
        }
        else Assert.Empty(result.Findings);
    }
}
