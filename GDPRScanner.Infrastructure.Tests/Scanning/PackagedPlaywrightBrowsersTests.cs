using GDPRScanner.Infrastructure.Diagnostics;

namespace GDPRScanner.Infrastructure.Tests.Scanning;

public sealed class PackagedPlaywrightBrowsersTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"gdpr-browser-test-{Guid.NewGuid():N}");

    [Fact]
    public async Task Prepare_CopiesAllBrowserFilesAndReusesCompletedCopyAcrossCallers()
    {
        var application = CreatePackage("1234");
        var cache = Path.Combine(_root, "temp");
        var copies = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => Task.Run(() => PackagedPlaywrightBrowsers.Prepare(application, cache))));

        Assert.Single(copies.Distinct());
        var browser = Path.Combine(copies[0], "chromium_headless_shell-1234", "chrome-headless-shell-win64");
        Assert.Equal("executable", File.ReadAllText(Path.Combine(browser, "chrome-headless-shell.exe")));
        Assert.Equal("resources", File.ReadAllText(Path.Combine(browser, "resources", "example.pak")));
        Assert.Equal(copies[0], PackagedPlaywrightBrowsers.Prepare(application, cache));
        Assert.Single(Directory.GetDirectories(Path.GetDirectoryName(copies[0])!));
    }

    [Fact]
    public void Prepare_UsesSeparateDirectoriesForDifferentBrowserVersions()
    {
        var first = PackagedPlaywrightBrowsers.Prepare(CreatePackage("1234"), Path.Combine(_root, "temp"));
        var second = PackagedPlaywrightBrowsers.Prepare(CreatePackage("1235"), Path.Combine(_root, "temp"));
        Assert.NotEqual(first, second);
        Assert.True(File.Exists(Path.Combine(first, "chromium_headless_shell-1234",
            "chrome-headless-shell-win64", "chrome-headless-shell.exe")));
    }

    [Fact]
    public void Prepare_MissingExecutableFailsBeforeCreatingACache()
    {
        var application = CreatePackage("1234");
        File.Delete(Path.Combine(application, "ms-playwright", "chromium_headless_shell-1234",
            "chrome-headless-shell-win64", "chrome-headless-shell.exe"));

        Assert.Throws<FileNotFoundException>(() =>
            PackagedPlaywrightBrowsers.Prepare(application, Path.Combine(_root, "temp")));
        Assert.False(Directory.Exists(Path.Combine(_root, "temp")));
    }

    private string CreatePackage(string revision)
    {
        var application = Path.Combine(_root, $"app-{revision}");
        var manifest = Path.Combine(application, ".playwright", "package");
        Directory.CreateDirectory(manifest);
        File.WriteAllText(Path.Combine(manifest, "browsers.json"),
            $$"""{"browsers":[{"name":"chromium-headless-shell","revision":"{{revision}}"}]}""");
        var browser = Path.Combine(application, "ms-playwright", $"chromium_headless_shell-{revision}",
            "chrome-headless-shell-win64");
        Directory.CreateDirectory(Path.Combine(browser, "resources"));
        File.WriteAllText(Path.Combine(browser, "chrome-headless-shell.exe"), "executable");
        File.WriteAllText(Path.Combine(browser, "resources", "example.pak"), "resources");
        return application;
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }
}
