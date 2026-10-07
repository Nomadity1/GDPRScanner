using GDPRScanner.Application.Abstractions;
using GDPRScanner.Infrastructure.Security;
using Microsoft.Playwright;


namespace GDPRScanner.Infrastructure.Scanning;

public class WebsiteScanner : IWebsiteScanner
{
    public async Task ScanAsync(
        string url,
        CancellationToken cancellationToken = default)
    {

        cancellationToken.ThrowIfCancellationRequested();

        // Validate the target URL before opening the browser
        if (!UrlSafetyValidator.IsAllowed(url))
        {
            throw new InvalidOperationException(
                "The target URL is not allowed.");
        }

        // Create a Playwright instance to handle browser automation
        using var playwright = await Playwright.CreateAsync();

        // Launch a Chromium browser in headless mode
        // headless mode = the browser runs without a graphical user interface
        await using var browser =
            await playwright.Chromium.LaunchAsync(
                new BrowserTypeLaunchOptions
                {
                    Headless = true
                });

        // Create an isolated browser context
        await using var context =
            await browser.NewContextAsync();

        // Create a new page within browser context
        var page = await context.NewPageAsync();

        // Navigate to the target URL and wait until the DOM content is fully loaded
        await page.GotoAsync(
            url,
            new PageGotoOptions
            {
                WaitUntil = WaitUntilState.DOMContentLoaded
            });

        // Check the final URL after possible redirects
        if (!UrlSafetyValidator.IsAllowed(page.Url))
        {
            throw new InvalidOperationException(
                "The final URL is not allowed.");
        }

        // Throwing an exception if tokens signal to cancel operation i.e. termination of tasks
        cancellationToken.ThrowIfCancellationRequested();
        // Here we will later start collecting observations

        }
    }
