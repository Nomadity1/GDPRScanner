using GDPRScanner.Infrastructure.Workers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace GDPRScanner.Api.Tests;

public class ScanTimeoutConfigurationTests
{
    [Fact]
    public async Task Api_UsesThreeMinuteScanBudgetByDefault()
    {
        await using var factory = new WebApplicationFactory<Program>();
        var options = factory.Services.GetRequiredService<IOptions<ScanWorkerOptions>>();
        Assert.Equal(180, options.Value.TimeoutSeconds);
        Assert.Equal(30, options.Value.FormTimeoutSeconds);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(240)]
    [InlineData(300)]
    public async Task Api_ReadsConfiguredScanBudget(int seconds)
    {
        await using var factory = FactoryWithTimeout(seconds);
        var options = factory.Services.GetRequiredService<IOptions<ScanWorkerOptions>>();
        Assert.Equal(seconds, options.Value.TimeoutSeconds);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(29)]
    [InlineData(301)]
    public void Api_RejectsInvalidScanBudgetsOnStartup(int seconds)
    {
        using var factory = FactoryWithTimeout(seconds);
        Assert.Throws<OptionsValidationException>(() => _ = factory.Services);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(60)]
    public async Task Api_ReadsConfiguredFormBudget(int seconds)
    {
        await using var factory = FactoryWithFormTimeout(seconds);
        Assert.Equal(seconds, factory.Services.GetRequiredService<IOptions<ScanWorkerOptions>>().Value.FormTimeoutSeconds);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(61)]
    public void Api_RejectsInvalidFormBudgets(int seconds)
    {
        using var factory = FactoryWithFormTimeout(seconds);
        Assert.Throws<OptionsValidationException>(() => _ = factory.Services);
    }

    private static WebApplicationFactory<Program> FactoryWithFormTimeout(int seconds) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Scanning:FormTimeoutSeconds"] = seconds.ToString()
                })));

    private static WebApplicationFactory<Program> FactoryWithTimeout(int seconds) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Scanning:TimeoutSeconds"] = seconds.ToString()
                })));
}
