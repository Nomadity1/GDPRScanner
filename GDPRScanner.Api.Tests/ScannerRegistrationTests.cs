using GDPRScanner.Infrastructure.Abstractions.Consent;
using GDPRScanner.Infrastructure.Scanning.Consent;
using GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;
using GDPRScanner.Infrastructure.Scanning;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Application.Services.Consent;
using GDPRScanner.Application.Services.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Abstractions.Scanning;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GDPRScanner.Api.Tests;

public class ScannerRegistrationTests
{
    [Fact]
    public async Task Api_CanResolveScannerInWorkerScope()
    {
        await using var factory = new WebApplicationFactory<Program>();

        // Use the API's actual registrations, just as ScanWorker does.
        // Resolving the scanner does not launch a browser or access a website.
        await using var scope = factory.Services.CreateAsyncScope();
        var scanner = scope.ServiceProvider.GetRequiredService<IWebsiteScanner>();

        Assert.IsType<WebsiteScanner>(scanner);
        // Results must survive the worker scope so a later API scope can retrieve them.
        var consentStore = scope.ServiceProvider.GetRequiredService<IConsentObservationStore>();
        await using var resultScope = factory.Services.CreateAsyncScope();
        Assert.Same(consentStore,
            resultScope.ServiceProvider.GetRequiredService<IConsentObservationStore>());
        var rejectStore = scope.ServiceProvider.GetRequiredService<IRejectResultStore>();
        Assert.Same(rejectStore,
            resultScope.ServiceProvider.GetRequiredService<IRejectResultStore>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<
            GDPRScanner.Application.Services.Consent.RejectComparisonService>());
        // Both contracts must resolve the same scoped detector used by WebsiteScanner.
        var consentScanner = scope.ServiceProvider.GetRequiredService<IConsentScanner>();
        Assert.IsType<ConsentScanner>(consentScanner);
        Assert.Same(consentScanner, scope.ServiceProvider.GetRequiredService<IConsentPageScanner>());
        Assert.IsType<PrivacyPolicyFetcher>(
            scope.ServiceProvider.GetRequiredService<IPrivacyPolicyFetcher>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<
            GDPRScanner.Application.Services.PrivacyPolicy.PrivacyPolicyService>());
    }
}
