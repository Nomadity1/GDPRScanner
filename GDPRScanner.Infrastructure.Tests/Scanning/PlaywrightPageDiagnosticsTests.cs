using GDPRScanner.Infrastructure.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using Moq;

namespace GDPRScanner.Infrastructure.Tests.Scanning;

public class PlaywrightPageDiagnosticsTests
{
    private static Mock<IPage> Page()
    {
        var browser = new Mock<IBrowser>();
        browser.SetupGet(x => x.IsConnected).Returns(true);
        var context = new Mock<IBrowserContext>();
        context.SetupGet(x => x.Browser).Returns(browser.Object);
        var page = new Mock<IPage>();
        page.SetupGet(x => x.Context).Returns(context.Object);
        page.SetupGet(x => x.Url).Returns("https://user:password@example.com/form?session=secret#private");
        return page;
    }

    [Fact]
    public void Crash_IdentifiesScanAndPhase_WithoutLeakingUrlCredentialsOrParameters()
    {
        var id = Guid.NewGuid();
        var page = Page();
        var logger = new LifecycleTestLogger();
        using var diagnostics = new PlaywrightPageDiagnostics(logger, id, "Baseline", CancellationToken.None);
        diagnostics.Watch(page.Object);
        page.Raise(x => x.Crash += null, page.Object, page.Object);
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Contains(id.ToString(), entry.Message);
        Assert.Contains("page crashed during Baseline", entry.Message);
        Assert.Contains("https://example.com/form", entry.Message);
        Assert.Contains("BrowserConnected=True", entry.Message);
        Assert.DoesNotContain("password", entry.Message);
        Assert.DoesNotContain("secret", entry.Message);
        Assert.DoesNotContain("private", entry.Message);
    }

    [Theory]
    [InlineData(false, LogLevel.Warning)]
    [InlineData(true, LogLevel.Information)]
    public void PageClose_DistinguishesCancellationFromUnexpectedClosure(bool cancelled, LogLevel expected)
    {
        var page = Page();
        var logger = new LifecycleTestLogger();
        using var cts = new CancellationTokenSource();
        using var diagnostics = new PlaywrightPageDiagnostics(logger, Guid.NewGuid(), "Reject", cts.Token);
        diagnostics.Watch(page.Object);
        if (cancelled) cts.Cancel();
        page.Raise(x => x.Close += null, page.Object, page.Object);
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(expected, entry.Level);
        Assert.Contains($"CancellationRequested={cancelled}", entry.Message);
    }

    [Fact]
    public void Dispose_UnsubscribesBeforeIntentionalContextClosure()
    {
        var page = Page();
        var logger = new LifecycleTestLogger();
        var diagnostics = new PlaywrightPageDiagnostics(logger, Guid.NewGuid(), "Accept", CancellationToken.None);
        diagnostics.Watch(page.Object);
        diagnostics.Dispose();
        page.Raise(x => x.Close += null, page.Object, page.Object);
        page.Raise(x => x.Crash += null, page.Object, page.Object);
        Assert.Empty(logger.Entries);
    }
}

internal sealed class LifecycleTestLogger : ILogger
{
    public List<(LogLevel Level, string Message)> Entries { get; } = new();
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel level) => true;
    public void Log<TState>(LogLevel level, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter) => Entries.Add((level, formatter(state, exception)));
}
