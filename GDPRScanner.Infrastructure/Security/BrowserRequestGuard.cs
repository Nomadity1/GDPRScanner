using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Security;

// Follow HTTP redirects explicitly: Playwright routing only intercepts the first hop.
// Optional logging and cancellation connect request handling to the scan that owns this browser.
internal sealed class BrowserRequestGuard(
    Func<string, Task<bool>> isAllowed, float timeoutMs, bool capturePolicyPdf = false,
    ILogger? logger = null, CancellationToken cancellationToken = default, Guid? scanId = null)
{
    // Fulfilled redirects leave page.Url at the requested address. Keep the validated
    // response address per main page so iframe traffic cannot replace the site's reference URL.
    private static readonly ConditionalWeakTable<IPage, MainPageAddress> MainPageAddresses = new();
    private sealed record DocumentAddress(string RequestedUrl, string FinalUrl);
    private sealed class MainPageAddress
    {
        public DocumentAddress? Current { get; set; }
    }

    internal static string GetFinalMainPageUrl(IPage page)
    {
        var browserUrl = page.Url;
        if (MainPageAddresses.TryGetValue(page, out var address)
            && address.Current is { } current && current.RequestedUrl == browserUrl)
            return current.FinalUrl;

        // Standalone collectors and client-side navigations may have no guarded response.
        return browserUrl;
    }

    public string? FinalDocumentUrl { get; private set; }
    public byte[]? PolicyPdfBytes { get; private set; }
    public string? PolicyPdfError { get; private set; }
    internal const int MaxPolicyPdfBytes = 20 * 1024 * 1024;

    public async Task HandleAsync(IRoute route)
    {
        var url = route.Request.Url;
        // A successful fulfill/abort completes the route, even if disposing its fetched response later fails.
        var routeHandled = false;
        try
        {
            for (var hop = 0; hop < 20; hop++)
            {
                // URL checks must respect cancellation too, including checks on redirected URLs.
                if (!await isAllowed(url).WaitAsync(cancellationToken))
                {
                    await route.AbortAsync("blockedbyclient");
                    routeHandled = true;
                    return;
                }
                // Limit each fetch and stop waiting when the overall scan is cancelled.
                var response = await route.FetchAsync(new RouteFetchOptions
                {
                    Url = url, MaxRedirects = 0, Timeout = timeoutMs
                }).WaitAsync(cancellationToken);
                try
                {
                    if (response.Status is 301 or 302 or 303 or 307 or 308 &&
                        response.Headers.TryGetValue("location", out var location))
                    {
                        if (!Uri.TryCreate(new Uri(url), location, out var target))
                        {
                            await route.AbortAsync("blockedbyclient");
                            routeHandled = true;
                            return;
                        }
                        url = target.AbsoluteUri;
                        continue;
                    }
                    var mainDocument = route.Request.IsNavigationRequest && route.Request.Frame.ParentFrame is null;
                    if (mainDocument)
                        FinalDocumentUrl = url;

                    // Headless Chromium may treat PDFs as downloads instead of DOM pages.
                    // Capture the validated response here and fulfill a harmless HTML placeholder.
                    // Other scanners keep the original behavior because this is opt-in.
                    if (capturePolicyPdf && mainDocument && response.Ok &&
                        response.Headers.TryGetValue("content-type", out var mediaType) &&
                        mediaType.Split(';')[0].Trim().Equals("application/pdf", StringComparison.OrdinalIgnoreCase))
                    {
                        if (response.Headers.TryGetValue("content-length", out var length) &&
                            long.TryParse(length, out var declaredLength) && declaredLength > MaxPolicyPdfBytes)
                            PolicyPdfError = "The policy PDF exceeds the supported size of 20 MB.";
                        else
                        {
                            PolicyPdfBytes = await response.BodyAsync();
                            if (PolicyPdfBytes.Length > MaxPolicyPdfBytes)
                            {
                                PolicyPdfBytes = null;
                                PolicyPdfError = "The policy PDF exceeds the supported size of 20 MB.";
                            }
                        }
                        await route.FulfillAsync(new RouteFulfillOptions
                        {
                            Status = response.Status,
                            ContentType = "text/html",
                            Body = "<!doctype html><html><body></body></html>"
                        });
                        routeHandled = true;
                        return;
                    }
                    var options = new RouteFulfillOptions { Response = response };
                    // Fulfillment retains the requested browser URL. Preserve relative HTML
                    // resource/link resolution using the actual response URL after redirects.
                    if (url != route.Request.Url && response.Headers.TryGetValue("content-type", out var type)
                        && type.Contains("text/html", StringComparison.OrdinalIgnoreCase))
                    {
                        var html = await response.TextAsync();
                        var baseTag = "<base href=\"" + System.Net.WebUtility.HtmlEncode(url) + "\">";
                        options.Body = System.Text.RegularExpressions.Regex.Replace(html,
                            "<head(?:\\s[^>]*)?>", m => m.Value + baseTag,
                            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        if (options.Body == html) options.Body = baseTag + html;
                    }
                    try
                    {
                        await route.FulfillAsync(options);
                        routeHandled = true;
                        if (mainDocument)
                            MainPageAddresses.GetValue(route.Request.Frame.Page, _ => new MainPageAddress())
                                .Current = new DocumentAddress(route.Request.Url, url);
                    }
                    catch (PlaywrightException exception)
                    {
                        System.Diagnostics.Debug.WriteLine(
                            $"route.FulfillAsync failed for '{url}': {exception}");
                        throw;
                    }
                    return;
                }
                finally { await response.DisposeAsync(); }
            }
            await route.AbortAsync("failed");
            routeHandled = true;
        }
        // Abort a cancelled request. Browser shutdown may already have removed the route.
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (!routeHandled) await TryAbortAsync(route, "aborted");
        }
        // Log navigation failures with context instead of silently losing the reason for a failed page.
        catch (PlaywrightException error)
        {
            // Only document failures are logged; omit query strings from the URL field.
            if (route.Request.IsNavigationRequest)
                logger?.LogWarning(error, "Scan {ScanId}: navigation request failed for {RequestUrl}.",
                    scanId, Uri.TryCreate(url, UriKind.Absolute, out var uri)
                        ? uri.GetLeftPart(UriPartial.Path) : "invalid URL");
            if (!routeHandled) await TryAbortAsync(route, "failed");
        }
    }
    // Only used as recovery: the target or route can disappear while another operation is finishing.
    private static async Task TryAbortAsync(IRoute route, string errorCode)
    {
        try { await route.AbortAsync(errorCode); }
        catch (PlaywrightException) { /* The browser/context may already have closed. */ }
        catch (InvalidOperationException error) when (error.Message == "Route is already handled!")
        {
            // Playwright completed this route during the race. Never retry or continue a blocked request.
        }
    }
}
