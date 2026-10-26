using GDPRScanner.Application.Models.Scanning;
using GDPRScanner.Application.Abstractions.Scanning;

namespace GDPRScanner.Infrastructure.Queues;

public class InMemoryScanQueue : IScanQueue
{
    private const int Capacity = 10;
    private readonly LinkedList<ScanJob> _jobs = new();
    private readonly object _lock = new();
    private readonly SemaphoreSlim _available = new(0);

    public ValueTask EnqueueAsync(ScanJob job, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(job);
        lock (_lock)
        {
            if (_jobs.Count >= Capacity)
                throw new InvalidOperationException("The scan queue is full. Please try again later.");
            _jobs.AddLast(job);
            _available.Release();
        }
        return ValueTask.CompletedTask;
    }

    public bool TryRemove(Guid scanId)
    {
        lock (_lock)
        {
            for (var node = _jobs.First; node is not null; node = node.Next)
            {
                if (node.Value.ScanId != scanId) continue;
                _jobs.Remove(node);
                // A reader may already own the signal. DequeueAsync handles an empty list in that case.
                _available.Wait(0);
                return true;
            }
            return false;
        }
    }

    public async ValueTask<ScanJob> DequeueAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            await _available.WaitAsync(cancellationToken);
            lock (_lock)
            {
                if (_jobs.First is not { } first) continue;
                _jobs.RemoveFirst();
                return first.Value;
            }
        }
    }
}
