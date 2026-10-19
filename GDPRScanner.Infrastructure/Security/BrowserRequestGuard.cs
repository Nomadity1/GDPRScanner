using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Security;

// Follow HTTP redirects explicitly: Playwright routing only intercepts the first hop.
internal sealed class BrowserRequestGuard(
    Func<string, Task<bool>> isAllowed, float timeoutMs, bool capturePolicyPdf = false)
{
    public string? FinalDocumentUrl { get; private set; }
    public byte[]? PolicyPdfBytes { get; private set; }
    public string? PolicyPdfError { get; private set; }
    internal const int MaxPolicyPdfBytes = 20 * 1024 * 1024;

    public async Task HandleAsync(IRoute route)
    {
        var url = route.Request.Url;
        try
        {
            for (var hop = 0; hop < 20; hop++)
            {
                if (!await isAllowed(url))
                {
                    await route.AbortAsync("blockedbyclient");
                    return;
                }
                var response = await route.FetchAsync(new RouteFetchOptions
                {
                    Url = url, MaxRedirects = 0, Timeout = timeoutMs
                });
                try
                {
                    if (response.Status is 301 or 302 or 303 or 307 or 308 &&
                        response.Headers.TryGetValue("location", out var location))
                    {
                        if (!Uri.TryCreate(new Uri(url), location, out var target))
                        {
                            await route.AbortAsync("blockedbyclient");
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
        }
        catch (PlaywrightException)
        {
            try { await route.AbortAsync("failed"); } catch (PlaywrightException) { }
        }
    }
}
