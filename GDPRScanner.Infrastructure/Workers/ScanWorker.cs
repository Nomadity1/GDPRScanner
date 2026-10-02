using System.ComponentModel;
using GDPRScanner.Application.Abstractions;
using GDPRScanner.Shared.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GDPRScanner.Infrastructure.Workers;

public class ScanWorker : BackgroundService
{
    private readonly IScanQueue _scanQueue;
    private readonly IScanStateStore _scanStateStore;
    private readonly IServiceScopeFactory _scopeFactory; // Built in function from Microsoft.Extensions.DependencyInjection
    private readonly ILogger<ScanWorker> _logger; // Built in function from Microsoft.Extensions.Logging

    public ScanWorker(
        IScanQueue scanQueue,
        IScanStateStore scanStateStore,
        IServiceScopeFactory scopeFactory,
        ILogger<ScanWorker> logger)
    {
        _scanQueue = scanQueue;
        _scanStateStore = scanStateStore;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        try
        {
            // Fortsätt hämta jobb tills applikationen stängs av.
            while (!stoppingToken.IsCancellationRequested)
            {
                // Väntar asynkront om kön är tom.
                var job = await _scanQueue.DequeueAsync(stoppingToken);

                // Hämta tillståndet som ScanService tidigare sparade.
                var state = _scanStateStore.Get(job.ScanId);

                if (state is null)
                {
                    _logger.LogWarning(
                        "Scan state was not found for {ScanId}.",
                        job.ScanId);

                    // Hoppa över jobbet och hämta nästa.
                    continue;
                }

                // Skanningen börjar nu.
                state.Status = ScanStatus.Running;
                state.ErrorMessage = null;
                _scanStateStore.Update(state);

                // Avbryt vid antingen:
                // - avstängning av applikationen
                // - uppnådd tidsgräns för jobbet.
                using var timeoutCts =
                    CancellationTokenSource.CreateLinkedTokenSource(
                        stoppingToken);

                // Exempelgräns för första prototypen.
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(60));

                try
                {
                    // Skapa ett eget scope för detta jobb.
                    // Det gör att scannern kan registreras som scoped.
                    await using var scope =
                        _scopeFactory.CreateAsyncScope();

                    var scanner = scope.ServiceProvider
                        .GetRequiredService<IWebsiteScanner>();

                    // Vänta tills detta jobb är färdigt.
                    // Först därefter hämtas nästa jobb från kön.
                    await scanner.ScanAsync(
                        job.Url,
                        timeoutCts.Token);

                    // Markera inte jobbet som lyckat om avbrytning
                    // redan begärts när scannern returnerar.
                    timeoutCts.Token.ThrowIfCancellationRequested();

                    state.Status = ScanStatus.Completed;
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    // Applikationen håller på att stängas av.
                    state.Status = ScanStatus.Failed;
                    state.ErrorMessage =
                        "The scan was interrupted because the service stopped.";
                }
                catch (OperationCanceledException)
                    when (timeoutCts.IsCancellationRequested)
                {
                    // Skanningen överskred tidsgränsen.
                    state.Status = ScanStatus.Failed;
                    state.ErrorMessage =
                        "The scan exceeded the time limit.";
                }
                catch (Exception ex)
                {
                    // Ett fel i en skanning ska inte stoppa nästa jobb.
                    state.Status = ScanStatus.Failed;
                    state.ErrorMessage =
                        "The scan could not be completed.";

                    // Tekniska detaljer loggas, inte skickas till användaren.
                    _logger.LogError(
                        ex,
                        "Scan {ScanId} failed.",
                        job.ScanId);
                }
                finally
                {
                    // Spara slutstatus oavsett hur skanningen avslutades.
                    _scanStateStore.Update(state);
                }
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Normal avstängning när workern väntar på nästa jobb.
        }
    }
}