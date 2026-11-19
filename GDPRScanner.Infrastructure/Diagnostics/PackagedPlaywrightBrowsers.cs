using System.Security.Cryptography;
using System.Text.Json;

namespace GDPRScanner.Infrastructure.Diagnostics;

// Stage the packaged Windows browser on a physical filesystem before launching it.
public static class PackagedPlaywrightBrowsers
{
    public static string Prepare(string applicationDirectory, string storageDirectory)
    {
        var source = Path.Combine(applicationDirectory, "ms-playwright");
        var manifest = File.ReadAllBytes(Path.Combine(applicationDirectory, ".playwright", "package", "browsers.json"));
        using var document = JsonDocument.Parse(manifest);
        var revision = document.RootElement.GetProperty("browsers").EnumerateArray()
            .Single(browser => browser.GetProperty("name").GetString() == "chromium-headless-shell")
            .GetProperty("revision").GetString()
            ?? throw new InvalidDataException("The packaged Chromium revision is missing.");
        var executable = Path.Combine($"chromium_headless_shell-{revision}",
            "chrome-headless-shell-win64", "chrome-headless-shell.exe");
        if (!File.Exists(Path.Combine(source, executable)))
            throw new FileNotFoundException("The published Chromium executable is missing.", Path.Combine(source, executable));

        var version = Convert.ToHexString(SHA256.HashData(manifest))[..16];
        var cache = Path.Combine(storageDirectory, "GDPRScanner", "playwright");
        var destination = Path.Combine(cache, version);
        if (File.Exists(Path.Combine(destination, executable)))
            return destination;

        Directory.CreateDirectory(cache);
        var staging = Path.Combine(cache, $"{version}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(staging);
        try
        {
            foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(staging, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }

            // Publish the completed directory atomically. Another worker may finish the same copy first.
            try
            {
                Directory.Move(staging, destination);
            }
            catch (IOException) when (File.Exists(Path.Combine(destination, executable)))
            {
            }

            return destination;
        }
        finally
        {
            if (Directory.Exists(staging))
                Directory.Delete(staging, recursive: true);
        }
    }
}
