using GDPRScanner.Application.Abstractions;
using GDPRScanner.Infrastructure.Scanning;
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
        Assert.IsType<PrivacyPolicyFetcher>(
            scope.ServiceProvider.GetRequiredService<IPrivacyPolicyFetcher>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<
            GDPRScanner.Application.Services.PrivacyPolicyService>());
    }
}
