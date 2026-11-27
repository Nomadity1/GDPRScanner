using System.Net;
using System.Net.Http.Json;
using GDPRScanner.Application.Abstractions.Analysis;
using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Domain.Entities.Findings;
using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Domain.Enums.Findings;
using GDPRScanner.Shared.Responses.Forms;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GDPRScanner.Api.Tests;

public sealed class FormEndpointTests
{
    [Fact]
    public async Task Get_ReturnsOnlyFormFindingsWithTheirEvidence()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = CreateClient(factory);
        var scanId = Guid.NewGuid();
        var otherScanId = Guid.NewGuid();
        var field = new FormFieldObservation { ScanId = scanId, FieldName = "email" };
        var form = new FormObservation
        {
            ScanId = scanId,
            SourcePageUrl = "https://example.com/contact",
            Method = "POST",
            IsStandalone = false,
            FieldObservations = [field]
        };
        var missingId = Guid.NewGuid();
        var finding = new Finding("FORM-004", FindingType.Observed, "Form fields", "Description",
            [form.FormId, field.FormFieldId, missingId])
        {
            FormFieldCategories = ["Email"]
        };
        factory.Services.GetRequiredService<IScanStateStore>().Add(new ScanState { Id = scanId, Url = form.SourcePageUrl });
        await factory.Services.GetRequiredService<IFormObservationStore>().SaveFormObservationsAsync(scanId, [form]);
        var store = factory.Services.GetRequiredService<IFindingStore>();
        await store.SaveAsync(scanId, [finding,
            new Finding("CONSENT-001", FindingType.PotentialIssue, "Consent", "Description", [form.FormId])]);
        await store.SaveAsync(otherScanId,
            [new Finding("FORM-OTHER", FindingType.Observed, "Other", "Description", [Guid.NewGuid()])]);

        var result = await client.GetFromJsonAsync<FormObservationResponse>($"/api/scans/{scanId}/forms");

        Assert.NotNull(result);
        Assert.Equal(scanId, result.ScanId);
        var observation = Assert.Single(result.Observations);
        Assert.Equal(form.FormId, observation.FormId);
        Assert.False(observation.IsStandalone);
        Assert.Equal(field.FormFieldId, Assert.Single(observation.FieldObservationList).FormFieldId);
        var returnedFinding = Assert.Single(result.Findings);
        Assert.Equal(finding.Id, returnedFinding.Id);
        Assert.Equal("FORM-004", returnedFinding.RuleId);
        Assert.Equal("Observed", returnedFinding.Type);
        Assert.Equal(finding.Title, returnedFinding.Title);
        Assert.Equal(finding.Description, returnedFinding.Description);
        Assert.Equal(["Email"], returnedFinding.FormFieldCategories);
        Assert.Collection(returnedFinding.Evidence,
            evidence => { Assert.Equal(form.FormId, evidence.ObservationId); Assert.Equal(form.SourcePageUrl, evidence.SourceUrl); },
            evidence => { Assert.Equal(field.FormFieldId, evidence.ObservationId); Assert.Equal(form.SourcePageUrl, evidence.SourceUrl); },
            evidence => { Assert.Equal(missingId, evidence.ObservationId); Assert.Null(evidence.SourceUrl); });
    }

    [Fact]
    public async Task Get_NoObservations_StillReturnsStoredFormFindings()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = CreateClient(factory);
        var scanId = Guid.NewGuid();
        var finding = new Finding("FORM-001", FindingType.Observed, "Form", "Description", [Guid.NewGuid()]);
        factory.Services.GetRequiredService<IScanStateStore>().Add(new ScanState { Id = scanId, Url = "https://example.com" });
        await factory.Services.GetRequiredService<IFindingStore>().SaveAsync(scanId, [finding]);

        var result = await client.GetFromJsonAsync<FormObservationResponse>($"/api/scans/{scanId}/forms");

        Assert.NotNull(result);
        Assert.Empty(result.Observations);
        Assert.Equal(finding.Id, Assert.Single(result.Findings).Id);
    }

    [Fact]
    public async Task Get_NoStoredResults_ReturnsEmptyArrays()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = CreateClient(factory);
        var scanId = Guid.NewGuid();
        factory.Services.GetRequiredService<IScanStateStore>().Add(new ScanState { Id = scanId, Url = "https://example.com" });

        var result = await client.GetFromJsonAsync<FormObservationResponse>($"/api/scans/{scanId}/forms");

        Assert.NotNull(result);
        Assert.Empty(result.Observations);
        Assert.Empty(result.Findings);
    }

    [Fact]
    public async Task Get_UnknownScan_ReturnsNotFound()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = CreateClient(factory);
        using var response = await client.GetAsync($"/api/scans/{Guid.NewGuid()}/forms");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }


    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, false, false, true)]
    [InlineData(true, false, false, false)]
    public async Task Get_PreservesRequiredFieldsAndPrivacyCheckEvidence(
        bool completed, bool linkFound, bool textFound, bool unclear)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = CreateClient(factory);
        var scanId = Guid.NewGuid();
        var form = new FormObservation
        {
            ScanId = scanId,
            SourcePageUrl = "https://example.com/contact",
            PrivacyInformationCheckCompleted = completed,
            PrivacyLinkFound = linkFound,
            PrivacyTextFound = textFound,
            AssociationIsUnclear = unclear,
            PrivacyInformationExcerpt = completed ? "Privacy information" : null,
            PrivacyInformation = linkFound || unclear
                ? new GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicyObservation(
                    GDPRScanner.Domain.Enums.PrivacyPolicies.PolicyDetectionStatus.Found,
                    searchCompleted: true, policyUrl: "https://example.com/privacy")
                : null,
            FieldObservations =
            [
                new FormFieldObservation { ScanId = scanId, FieldName = "email", IsRequired = true, RequiredSource = "AriaRequired", IsVisible = true },
                new FormFieldObservation { ScanId = scanId, FieldName = "phone", IsRequired = false, IsVisible = false },
                new FormFieldObservation { ScanId = scanId, FieldName = "preferences", IsRequired = true, RequiredScope = "Group", RequiredSource = "FormConfiguration", IsVisible = true }
            ]
        };
        factory.Services.GetRequiredService<IScanStateStore>().Add(new ScanState { Id = scanId, Url = form.SourcePageUrl });
        await factory.Services.GetRequiredService<IFormObservationStore>().SaveFormObservationsAsync(scanId, [form]);

        var result = await client.GetFromJsonAsync<FormObservationResponse>($"/api/scans/{scanId}/forms");

        var returned = Assert.Single(result!.Observations);
        Assert.True(returned.FieldObservations.Single(field => field.FieldName == "email").IsRequired);
        Assert.Equal("AriaRequired", returned.FieldObservations.Single(field => field.FieldName == "email").RequiredSource);
        Assert.True(returned.FieldObservations.Single(field => field.FieldName == "email").IsVisible);
        Assert.False(returned.FieldObservations.Single(field => field.FieldName == "phone").IsVisible);
        Assert.Equal("Group", returned.FieldObservations.Single(field => field.FieldName == "preferences").RequiredScope);
        Assert.False(returned.FieldObservations.Single(field => field.FieldName == "phone").IsRequired);
        Assert.Equal(completed, returned.PrivacyInformationCheckCompleted);
        Assert.Equal(linkFound, returned.PrivacyLinkFound);
        Assert.Equal(textFound, returned.PrivacyTextFound);
        Assert.Equal(unclear, returned.AssociationIsUnclear);
        Assert.Equal(form.PrivacyInformation?.PolicyUrl, returned.PrivacyInformationUrl);
        Assert.Equal(form.PrivacyInformationExcerpt, returned.PrivacyInformationExcerpt);
    }


    [Theory]
    [InlineData("Contact us", "AriaLabel", "Contact", "Name", "Contact us")]
    [InlineData(null, null, "Newsletter", "NavigationLink", "Subscribe")]
    [InlineData("Enquiry", "FormHeading", null, null, null)]
    [InlineData(null, null, null, null, null)]
    public async Task Get_PreservesFormIdentificationWithoutInventingALabel(
        string? name, string? nameSource, string? purpose, string? purposeSource, string? evidence)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = CreateClient(factory);
        var scanId = Guid.NewGuid();
        var form = new FormObservation
        {
            ScanId = scanId, SourcePageUrl = "https://example.com/generic",
            PageLanguage = "en", LanguageFallbackFrom = "sv",
            Identification = name is null && purpose is null ? null : new FormIdentification
            {
                Name = name, NameSource = nameSource, Purpose = purpose,
                PurposeSource = purposeSource, Evidence = evidence
            }
        };
        factory.Services.GetRequiredService<IScanStateStore>().Add(new ScanState { Id = scanId, Url = form.SourcePageUrl });
        await factory.Services.GetRequiredService<IFormObservationStore>().SaveFormObservationsAsync(scanId, [form]);

        var result = await client.GetFromJsonAsync<FormObservationResponse>($"/api/scans/{scanId}/forms");

        var returnedForm = Assert.Single(result!.Observations);
        Assert.Equal("en", returnedForm.PageLanguage);
        Assert.Equal("sv", returnedForm.LanguageFallbackFrom);
        var returned = returnedForm.Identification;
        Assert.Equal(name, returned?.Name);
        Assert.Equal(nameSource, returned?.NameSource);
        Assert.Equal(purpose, returned?.Purpose);
        Assert.Equal(purposeSource, returned?.PurposeSource);
        Assert.Equal(evidence, returned?.Evidence);
        if (form.Identification is null) Assert.Null(returned);
    }

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
