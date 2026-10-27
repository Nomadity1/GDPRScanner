using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Diagnostics;

// Observe pages while their scenario runs. Dispose this before intentionally closing the context.
internal sealed class PlaywrightPageDiagnostics(
    ILogger logger, Guid scanId, string phase, CancellationToken token) : IDisposable
{
    private readonly List<IPage> _pages = new();
    private readonly Stopwatch _timer = Stopwatch.StartNew();

    public void Watch(IPage page)
    {
        _pages.Add(page);
        page.Crash += OnCrash;
        page.Close += OnClose;
    }

    private void OnCrash(object? sender, IPage page) => logger.LogError(
        "Scan {ScanId}: page crashed during {Phase}. Url={PageUrl} BrowserConnected={BrowserConnected} " +
        "PageClosed={PageClosed} CancellationRequested={CancellationRequested} ElapsedMs={ElapsedMs}",
        scanId, phase, SafeUrl(page.Url), page.Context.Browser?.IsConnected,
        page.IsClosed, token.IsCancellationRequested, _timer.ElapsedMilliseconds);

    private void OnClose(object? sender, IPage page)
    {
        // A cancellation deliberately closes the browser. Do not report that as a new scan error.
        var level = token.IsCancellationRequested ? LogLevel.Information : LogLevel.Warning;
        logger.Log(level,
            "Scan {ScanId}: page closed during {Phase}. Url={PageUrl} BrowserConnected={BrowserConnected} " +
            "CancellationRequested={CancellationRequested} ElapsedMs={ElapsedMs}",
            scanId, phase, SafeUrl(page.Url), page.Context.Browser?.IsConnected,
            token.IsCancellationRequested, _timer.ElapsedMilliseconds);
    }

    private static string SafeUrl(string url)
    {
        // Diagnostic fields do not need credentials, form parameters, fragments or full data URLs.
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return "unknown";
        if (uri.Scheme is not ("http" or "https")) return uri.Scheme;
        return uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped);
    }

    public void Dispose()
    {
        foreach (var page in _pages)
        {
            page.Crash -= OnCrash;
            page.Close -= OnClose;
        }
        _pages.Clear();
    }
}
