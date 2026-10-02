using GDPRScanner.Application.Abstractions;
using GDPRScanner.Application.Models;
using System.Threading.Channels;

namespace GDPRScanner.Infrastructure.Queues
{
    public class InMemoryScanQueue : IScanQueue
    {
        // The queue is implemented using a bounded channel, which
        // allows for asynchronous communication between producers
        // (enqueueing jobs) and consumers (dequeueing jobs)
        private readonly Channel<ScanJob> _queue;

        public InMemoryScanQueue()
        {
            // Limit number of jobs in queue
            var options = new BoundedChannelOptions(10)
            {
                // Only one worker will read from the queue at a time
                SingleReader = true,

                // Several producers can write to the queue at the same time
                SingleWriter = false,

                // Specifies the behaviour when the queue is full
                // => Do not drop jobs to make room
                // => TryWrite (below) will be false if the queue is full
                FullMode = BoundedChannelFullMode.Wait
            };
            // Creates the channel with specified options (max 10)
            _queue = Channel.CreateBounded<ScanJob>(options);
        }

        // ValueTask is used to avoid unnecessary allocations when the operation completes synchronously
        public ValueTask EnqueueAsync(
            ScanJob job,
            CancellationToken cancellationToken = default)
        {
            // Do not add the job if the call has already been cancelled
            cancellationToken.ThrowIfCancellationRequested();

            ArgumentNullException.ThrowIfNull(job);

            // Try to add the job directly
            // TryWrite does not wait for a free slot
            if (!_queue.Writer.TryWrite(job))
            {
                throw new InvalidOperationException(
                    "The scan queue is full. Please try again later.");
            }

            // The job has been accepted into the queue
            // The actual scanning has not been performed yet
            return ValueTask.CompletedTask;
        }

        public ValueTask<ScanJob> DequeueAsync(
            CancellationToken cancellationToken = default)
        {
            // Get the next job and remove it from the queue
            // If the queue is empty, the method waits asynchronously
            // until a job is available or until the worker is cancelled
            return _queue.Reader.ReadAsync(cancellationToken);
        }
    }
}
