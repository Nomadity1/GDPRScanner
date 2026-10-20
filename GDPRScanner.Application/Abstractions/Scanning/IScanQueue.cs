using GDPRScanner.Application.Models.Scanning;


namespace GDPRScanner.Application.Abstractions.Scanning
{
    public interface IScanQueue
    {
        // Valuetask represents an asynchronous operation that may
        // complete synchronously and return a result immediately,
        // or may complete asynchronously and return a result later.
        // It is used to optimize performance in scenarios where the
        // result is already available and doesn't require an asynchronous operation.
        ValueTask EnqueueAsync(ScanJob job, 
            CancellationToken cancellationToken = default);

        ValueTask<ScanJob> DequeueAsync(CancellationToken 
            cancellationToken = default);
    }
}
