using GDPRScanner.Application.Abstractions;
using Microsoft.Playwright;


namespace GDPRScanner.Infrastructure.Scanning;

public class WebsiteScanner : IWebsiteScanner
{
    public async Task ScanAsync(
        string url,
        CancellationToken cancellationToken = default)
    {
        {
            cancellationToken.ThrowIfCancellationRequested();


            // Creating a Playwright instance to handle browser automation
            using var playwright = await Playwright.CreateAsync();

            // Launching a Chromium browser in headless mode
            // headless mode means the browser runs without a graphical user interface
            await using var browser =
                await playwright.Chromium.LaunchAsync(
                    new BrowserTypeLaunchOptions
                    {
                        Headless = true
                    });

            // Creating a new browser context, which is an isolated environment for the browser
            //      The browser closes after the using block, ensuring resources are released properly
            await using var context =
                await browser.NewContextAsync();

            // Creating a new page within the browser context to navigate to the specified URL
            var page = await context.NewPageAsync();

            // Navigating to the specified URL and waiting until the DOM content is fully loaded
            await page.GotoAsync(
                url,
                new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.DOMContentLoaded
                });

            // Here we will later start collecting observations

            // Throwing an exception if tokens signal to cancel operation i.e. termination of tasks
            cancellationToken.ThrowIfCancellationRequested();
        }
    }
}
