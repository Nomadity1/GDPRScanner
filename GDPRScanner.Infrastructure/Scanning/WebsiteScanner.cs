using GDPRScanner.Application.Abstractions;


namespace GDPRScanner.Infrastructure.Scanning;

public class WebsiteScanner : IWebsiteScanner
{
    public async Task ScanAsync(
        string url,
        CancellationToken cancellationToken = default)
    {
        await ScanPageAsync(url, cancellationToken);
    }

    private async Task ScanPageAsync(
        string url,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Playwright will be implemented here later.

        await Task.CompletedTask;

        // For development of Playwright scanning here 
        //using var playwright = await Playwright.CreateAsync();

        //await using var browser =
        //    await playwright.Chromium.LaunchAsync();

        //var page = await browser.NewPageAsync();

        //await page.GotoAsync(url);

        // Here we will later start collecting observations
    }
}
