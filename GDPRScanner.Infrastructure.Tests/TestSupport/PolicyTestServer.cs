using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace GDPRScanner.Infrastructure.Tests.TestSupport;

// Serves deterministic HTML over loopback. No test requires a public website.
internal sealed class PolicyTestServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly ConcurrentBag<Task> _requests = new();
    private readonly Task _acceptLoop;
    // Per-test HTML fixtures, isolated to this server instance.
    public ConcurrentDictionary<string, string> HtmlPages { get; } = new();
    public ConcurrentDictionary<string, (byte[] Body, string ContentType, int Status)> BinaryPages { get; } = new();
    public ConcurrentDictionary<string, string> RedirectPages { get; } = new();
    // Allow deterministic non-success HTML responses without relying on a real site's access protection.
    public ConcurrentDictionary<string, int> HttpStatusCodes { get; } = new();
    public string Origin { get; }
    public string? RedirectDestination { get; set; }
    public ConcurrentBag<string> ReceivedPaths { get; } = new();
    public TaskCompletionSource<bool> SlowRequestStarted { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public PolicyTestServer()
    {
        _listener.Start();
        Origin = $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}";
        _acceptLoop = AcceptAsync();
    }

    // Allow only this server's exact origin through the internal test constructor.
    public Task<bool> IsAllowedAsync(string url) => Task.FromResult(
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        uri.GetLeftPart(UriPartial.Authority) == Origin);

    private async Task AcceptAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                try
                {
                    var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                    _requests.Add(ServeAsync(client));
                }
                catch (SocketException ex) when (ex.SocketErrorCode == SocketError.OperationAborted)
                {
                    // Windows can abort a pending accept when its initiating thread exits.
                    // Keep listening unless this server has been asked to shut down.
                }
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
        catch (SocketException) when (_stop.IsCancellationRequested) { }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                await using var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
                var request = await reader.ReadLineAsync(_stop.Token);
                if (request is null) return;
                while (!string.IsNullOrEmpty(await reader.ReadLineAsync(_stop.Token))) { }
                var path = request.Split(' ')[1];
                ReceivedPaths.Add(path);

                // Simulate a server that accepts a connection but never sends headers.
                if (path == "/slow")
                {
                    SlowRequestStarted.TrySetResult(true);
                    await Task.Delay(Timeout.Infinite, _stop.Token);
                    return;
                }
                if (path == "/disconnect") return;

                if (RedirectPages.TryGetValue(path, out var redirect))
                {
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(
                        $"HTTP/1.1 302 Found\r\nLocation: {redirect}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), _stop.Token);
                    return;
                }
                if (BinaryPages.TryGetValue(path, out var binary))
                {
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(
                        $"HTTP/1.1 {binary.Status} Test\r\nContent-Type: {binary.ContentType}\r\nContent-Length: {binary.Body.Length}\r\n" +
                        "Content-Disposition: attachment; filename=policy.pdf\r\nConnection: close\r\n\r\n"), _stop.Token);
                    await stream.WriteAsync(binary.Body, _stop.Token);
                    return;
                }
                var status = HttpStatusCodes.TryGetValue(path, out var code) ? $"{code} Test" : "200 OK";
                var extraHeaders = "";
                string body;
                if (HtmlPages.TryGetValue(path, out var customBody))
                {
                    body = customBody;
                }
                else switch (path)
                {
                    case "/":
                        body = "<html><body><a href='/redirect-policy'>Integritetspolicy</a>" +
                            "<a href='/kakor'>Om kakor</a></body></html>";
                        break;
                    case "/english":
                        body = "<html><body><a href='/redirect-policy'>Privacy Policy</a></body></html>";
                        break;
                    case "/changing-links":
                        body = "<html><body>" +
                            string.Concat(Enumerable.Range(0, 200).Select(i => $"<a href='/item-{i}'>Menu {i}</a>")) +
                            "<a href='/redirect-policy'>Personuppgiftspolicy - Privacy Policy</a>" +
                            "<a href='/cookie-policy'>Cookie Policy</a>" +
                            "<script>setInterval(() => { const a = document.createElement('a');" +
                            "a.href='/banner'; a.innerText='Banner'; document.body.prepend(a); }, 5);</script>" +
                            "</body></html>";
                        break;
                    case "/missing":
                        body = "<html><body><a href='/contact'>Contact</a></body></html>";
                        break;
                    case "/broken":
                        body = "<html><body><a href='/error'>Privacy Policy</a></body></html>";
                        break;
                    case "/blocked-policy":
                        body = $"<html><body><a href='{RedirectDestination}'>Privacy Policy</a></body></html>";
                        break;
                    case "/redirect-chain":
                        status = "302 Found";
                        extraHeaders = "Location: /blocked-redirect\r\n";
                        body = "";
                        break;
                    case "/blocked-redirect":
                        status = "302 Found";
                        extraHeaders = $"Location: {RedirectDestination}\r\n";
                        body = "";
                        break;
                    case "/redirect-policy":
                        status = "302 Found";
                        extraHeaders = "Location: /policy\r\n";
                        body = "";
                        break;
                    case "/policy":
                        body = """
                            <!doctype html><html><head><title>Controlled privacy policy</title>
                            <style>.hidden { display: none; }</style></head><body>
                            <h1>Privacy policy</h1><p>We keep account data for thirty days.</p>
                            <p class="hidden">HIDDEN_SECRET</p><p hidden>HIDDEN_ATTRIBUTE</p>
                            <script>const value = 'SCRIPT_SECRET';</script>
                            </body></html>
                            """;
                        break;
                    case "/consent":
                        body = """
                            <!doctype html>
                            <html lang="sv">
                            <head>
                                <meta charset="utf-8">
                                <title>Consent test page</title>
                            </head>
                            <body>
                                <h1>Testsida</h1>

                                <div id="cookie-banner" role="dialog"
                                     aria-label="Samtycke till cookies">
                                    <p>Vi använder cookies. Välj ditt samtycke.</p>

                                    <button id="accept-cookies"
                                            onclick="document.body.dataset.choice = 'accepted'">
                                        Acceptera alla
                                    </button>

                                    <button id="reject-cookies"
                                            onclick="document.body.dataset.choice = 'rejected'">
                                        Avvisa alla
                                    </button>
                                </div>
                            </body>
                            </html>
                            """;
                        break;
                    case "/consent-english":
                        body = """
                            <!doctype html>
                            <html lang="en">
                            <head>
                                <meta charset="utf-8">
                                <title>English consent test page</title>
                            </head>
                            <body>
                                <div id="cookie-banner" role="dialog"
                                     aria-label="Cookie consent">
                                    <p>We use cookies. Choose your consent preferences.</p>
                                    <button id="accept-cookies">Accept all</button>
                                    <button id="reject-cookies">Reject all</button>
                                </div>
                            </body>
                            </html>
                            """;
                        break;
                    default:
                        status = "503 Service Unavailable";
                        body = "<html><body>Server unavailable</body></html>";
                        break;
                }
                var bytes = Encoding.UTF8.GetBytes(body);
                var headers = Encoding.ASCII.GetBytes(
                    $"HTTP/1.1 {status}\r\nContent-Type: text/html; charset=utf-8\r\n" +
                    $"Content-Length: {bytes.Length}\r\nConnection: close\r\n{extraHeaders}\r\n");
                await stream.WriteAsync(headers, _stop.Token);
                await stream.WriteAsync(bytes, _stop.Token);
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
            catch (IOException) { /* Chromium may close a cancelled request. */ }
        }
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        await _acceptLoop;
        _listener.Stop();
        await Task.WhenAll(_requests);
        _stop.Dispose();
    }
}
