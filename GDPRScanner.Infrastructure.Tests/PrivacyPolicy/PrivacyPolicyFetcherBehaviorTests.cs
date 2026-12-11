using GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;
using Microsoft.Playwright;
using Moq;

namespace GDPRScanner.Infrastructure.Tests.PrivacyPolicy;

// Exercise retrieval outcomes without launching Chromium or contacting websites.
public class PrivacyPolicyFetcherBehaviorTests
{
    private const string Url = "https://example.com/privacy";
    private readonly Mock<IPlaywright> _playwright = new();
    private readonly Mock<IBrowserType> _chromium = new();
    private readonly Mock<IBrowser> _browser = new();
    private readonly Mock<IBrowserContext> _context = new();
    private readonly Mock<IPage> _page = new();
    private readonly Mock<ILocator> _body = new();
    private readonly Mock<ILocator> _collapsedSections = new();
    private readonly Mock<IResponse> _response = new();
    private Func<IRoute, Task> _routeHandler = null!;

    public PrivacyPolicyFetcherBehaviorTests()
    {
        _playwright.SetupGet(x => x.Chromium).Returns(_chromium.Object);
        _chromium.Setup(x => x.LaunchAsync(It.IsAny<BrowserTypeLaunchOptions>()))
            .ReturnsAsync(_browser.Object);
        _browser.Setup(x => x.NewContextAsync(It.IsAny<BrowserNewContextOptions>()))
            .ReturnsAsync(_context.Object);
        _browser.Setup(x => x.DisposeAsync()).Returns(ValueTask.CompletedTask);
        _context.Setup(x => x.DisposeAsync()).Returns(ValueTask.CompletedTask);
        _context.Setup(x => x.RouteAsync("**/*", It.IsAny<Func<IRoute, Task>>(),
                It.IsAny<BrowserContextRouteOptions>()))
            .Callback<string, Func<IRoute, Task>, BrowserContextRouteOptions>(
                (_, handler, _) => _routeHandler = handler)
            .ReturnsAsync(Mock.Of<IAsyncDisposable>());
        _context.Setup(x => x.NewPageAsync()).ReturnsAsync(_page.Object);
        _response.SetupGet(x => x.Ok).Returns(true);
        _page.Setup(x => x.GotoAsync(Url, It.IsAny<PageGotoOptions>()))
            .ReturnsAsync(_response.Object);
        _page.SetupGet(x => x.Url).Returns(Url);
        _page.Setup(x => x.TitleAsync()).ReturnsAsync("Privacy policy");
        _page.Setup(x => x.Locator("body", It.IsAny<PageLocatorOptions>()))
            .Returns(_body.Object);
        _page.Setup(x => x.Locator("div.env-collapse", It.IsAny<PageLocatorOptions>()))
            .Returns(_collapsedSections.Object);
        _collapsedSections.Setup(x => x.EvaluateAllAsync<string[]>(It.IsAny<string>(), It.IsAny<object>()))
            .ReturnsAsync(Array.Empty<string>());
        var links = new Mock<ILocator>();
        _page.Setup(x => x.Locator("a[href]", It.IsAny<PageLocatorOptions>())).Returns(links.Object);
        links.Setup(x => x.EvaluateAllAsync<string[]>(It.IsAny<string>(), It.IsAny<object>())).ReturnsAsync(Array.Empty<string>());
        _body.Setup(x => x.InnerTextAsync(It.IsAny<LocatorInnerTextOptions>()))
            .ReturnsAsync("  Our privacy policy text.  ");
    }

    private PrivacyPolicyFetcher CreateFetcher() => new(
        () => Task.FromResult(_playwright.Object),
        url => Task.FromResult(url.StartsWith("https://example.com/", StringComparison.Ordinal)));

    [Fact]
    public async Task Fetch_ReturnsContentAndMetadata_AndDisposesResources()
    {
        var id = Guid.NewGuid();
        _page.SetupGet(x => x.Url).Returns("https://example.com/final-policy");
        var before = DateTimeOffset.UtcNow;

        var result = await CreateFetcher().FetchAsync(id, Url);

        Assert.Equal(id, result.ObservationId);
        Assert.Equal("https://example.com/final-policy", result.FinalUrl);
        Assert.Equal("Privacy policy", result.PageTitle);
        Assert.Equal("Our privacy policy text.", result.Text);
        Assert.InRange(result.RetrievedAtUtc, before, DateTimeOffset.UtcNow);
        VerifyDisposed();
    }

    [Fact]
    public async Task Fetch_IncludesVisibleTextAndCollapsedPolicySections()
    {
        _body.Setup(x => x.InnerTextAsync(It.IsAny<LocatorInnerTextOptions>()))
            .ReturnsAsync("Visible policy information.");
        _collapsedSections.Setup(x => x.EvaluateAllAsync<string[]>(It.IsAny<string>(), It.IsAny<object>()))
            .ReturnsAsync(new[] { "Your rights.", "Our legal basis." });

        var result = await CreateFetcher().FetchAsync(Guid.NewGuid(), Url);

        Assert.Equal(string.Join(Environment.NewLine,
            "Visible policy information.", "Your rights.", "Our legal basis."), result.Text);
        VerifyDisposed();
    }

    [Fact]
    public async Task Fetch_ReturnsCollapsedPolicyText_WhenVisibleTextIsEmpty()
    {
        _body.Setup(x => x.InnerTextAsync(It.IsAny<LocatorInnerTextOptions>()))
            .ReturnsAsync("   ");
        _collapsedSections.Setup(x => x.EvaluateAllAsync<string[]>(It.IsAny<string>(), It.IsAny<object>()))
            .ReturnsAsync(new[] { "Policy information inside a collapsed section." });

        var result = await CreateFetcher().FetchAsync(Guid.NewGuid(), Url);

        Assert.Equal("Policy information inside a collapsed section.", result.Text);
        VerifyDisposed();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Fetch_TranslatesBrowserFailure(bool timeout)
    {
        Exception failure = timeout
            ? new System.TimeoutException("Navigation timed out")
            : new PlaywrightException("net::ERR_CONNECTION_REFUSED");
        _page.Setup(x => x.GotoAsync(Url, It.IsAny<PageGotoOptions>()))
            .ThrowsAsync(failure);

        if (timeout)
            await Assert.ThrowsAsync<System.TimeoutException>(() => CreateFetcher().FetchAsync(Guid.NewGuid(), Url));
        else
            await Assert.ThrowsAsync<HttpRequestException>(() => CreateFetcher().FetchAsync(Guid.NewGuid(), Url));
        VerifyDisposed();
    }

    [Fact]
    public async Task Fetch_RejectsHttpErrorPage()
    {
        _response.SetupGet(x => x.Ok).Returns(false);
        await Assert.ThrowsAsync<HttpRequestException>(() => CreateFetcher().FetchAsync(Guid.NewGuid(), Url));
        _body.Verify(x => x.InnerTextAsync(It.IsAny<LocatorInnerTextOptions>()), Times.Never);
        VerifyDisposed();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Fetch_RejectsEmptyText(bool hasEmptyCollapsedSections)
    {
        _body.Setup(x => x.InnerTextAsync(It.IsAny<LocatorInnerTextOptions>())).ReturnsAsync("   ");
        if (hasEmptyCollapsedSections)
            _collapsedSections.Setup(x => x.EvaluateAllAsync<string[]>(It.IsAny<string>(), It.IsAny<object>()))
                .ReturnsAsync(new[] { "", "   " });
        await Assert.ThrowsAsync<HttpRequestException>(() => CreateFetcher().FetchAsync(Guid.NewGuid(), Url));
        VerifyDisposed();
    }

    [Fact]
    public async Task Fetch_RejectsUnsafeFinalUrl()
    {
        _page.SetupGet(x => x.Url).Returns("http://localhost/private");
        await Assert.ThrowsAsync<HttpRequestException>(() => CreateFetcher().FetchAsync(Guid.NewGuid(), Url));
        _body.Verify(x => x.InnerTextAsync(It.IsAny<LocatorInnerTextOptions>()), Times.Never);
    }

    [Fact]
    public async Task Fetch_CancelsPendingNavigation_AndDisposesResources()
    {
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = new TaskCompletionSource<IResponse?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _page.Setup(x => x.GotoAsync(Url, It.IsAny<PageGotoOptions>()))
            .Callback(() => entered.TrySetResult(true)).Returns(pending.Task);
        using var cancellation = new CancellationTokenSource();
        var fetch = CreateFetcher().FetchAsync(Guid.NewGuid(), Url, cancellation.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fetch.WaitAsync(TimeSpan.FromSeconds(5)));
        VerifyDisposed();
        // Release the simulated browser operation and let its cancellation check finish.
        pending.TrySetResult(_response.Object);
    }

    [Fact]
    public async Task Fetch_BlocksUnsafeBrowserRequests()
    {
        await CreateFetcher().FetchAsync(Guid.NewGuid(), Url);
        var request = new Mock<IRequest>();
        request.SetupGet(x => x.Url).Returns("http://localhost/private");
        var route = new Mock<IRoute>();
        route.SetupGet(x => x.Request).Returns(request.Object);
        route.Setup(x => x.AbortAsync("blockedbyclient")).Returns(Task.CompletedTask);

        await _routeHandler(route.Object);

        route.Verify(x => x.AbortAsync("blockedbyclient"), Times.Once);
        route.Verify(x => x.ContinueAsync(It.IsAny<RouteContinueOptions>()), Times.Never);
    }

    private void VerifyDisposed()
    {
        _context.Verify(x => x.DisposeAsync(), Times.Once);
        // The shared session explicitly closes the browser before disposing its Playwright driver.
        _browser.Verify(x => x.CloseAsync(It.IsAny<BrowserCloseOptions>()), Times.Once);
        _playwright.Verify(x => x.Dispose(), Times.Once);
    }
}
