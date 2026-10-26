using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Application.Services.Scanning;

// One shared instance coordinates cancellation, job startup and completion in this process.
// The lock prevents cancellation from being overwritten by a simultaneous worker transition.
public sealed class ScanCancellationService(IScanStateStore states, IScanQueue queue)
{
    private readonly object _lock = new();
    private readonly Dictionary<Guid, (CancellationTokenSource Source, Task? Dispatch)> _running = new();

    public ScanState? TryStart(Guid scanId, out CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            cancellationToken = CancellationToken.None;
            var state = states.Get(scanId);
            // Includes jobs cancelled after dequeue but before the worker could start them.
            if (state?.Status != ScanStatus.Queued) return null;
            var source = new CancellationTokenSource();
            _running.Add(scanId, (source, null));
            cancellationToken = source.Token;
            state.Status = ScanStatus.Running;
            state.StartedAtUtc = DateTime.UtcNow;
            state.CompletedAtUtc = null;
            state.Phase = ScanPhase.StartingBrowser;
            state.Revision++;
            state.ErrorMessage = null;
            states.Update(state);
            return state;
        }
    }

    public ScanState? RequestCancellation(Guid scanId)
    {
        lock (_lock)
        {
            var state = states.Get(scanId);
            if (state is null) return null;
            if (state.Status == ScanStatus.Queued)
            {
                queue.TryRemove(scanId);
                state.Status = ScanStatus.Cancelled;
                state.CompletedAtUtc = DateTime.UtcNow;
                state.Phase = null;
                state.Revision++;
                state.ErrorMessage = null;
                states.Update(state);
            }
            else if (state.Status == ScanStatus.Running && _running.TryGetValue(scanId, out var running))
            {
                // Only the worker can confirm Cancelled after the browser and its work have stopped.
                state.Status = ScanStatus.Cancelling;
                state.Revision++;
                state.ErrorMessage = null;
                states.Update(state);
                // Run cancellation callbacks outside this lock so browser shutdown cannot block API/status transitions.
                var dispatch = running.Source.CancelAsync();
                _running[scanId] = (running.Source, dispatch);
            }
            // Repeated cancellation and cancellation of finished scans are harmless.
            return states.Get(scanId);
        }
    }

    // Use the same lock as cancellation so a progress update cannot revive a cancelled/finished scan.
    public ScanState? UpdateProgress(Guid scanId, ScanPhase phase)
    {
        lock (_lock)
        {
            var current = states.Get(scanId);
            if (current is null || current.Status is not (ScanStatus.Running or ScanStatus.Cancelling))
                return null;
            if (current.Status == ScanStatus.Cancelling && phase != ScanPhase.ClosingBrowser)
                return null;
            if (current.Phase != phase)
            {
                current.Phase = phase;
                current.Revision++;
                states.Update(current);
            }
            return current;
        }
    }

    public void Finish(ScanState state, bool cleanupFailed)
    {
        lock (_lock)
        {
            // A cancellation accepted before completion wins, unless cleanup itself was unsafe.
            var current = states.Get(state.Id);
            if (!cleanupFailed && current?.Status == ScanStatus.Cancelling)
            {
                state.Status = ScanStatus.Cancelled;
                state.ErrorMessage = null;
            }
            // The worker owns an older snapshot; preserve the latest timing/revision when it finishes.
            state.StartedAtUtc = current?.StartedAtUtc ?? state.StartedAtUtc;
            state.CompletedAtUtc = DateTime.UtcNow;
            state.Phase = null;
            state.Revision = (current?.Revision ?? state.Revision) + 1;
            states.Update(state);
            if (_running.Remove(state.Id, out var running))
            {
                if (running.Dispatch is null) running.Source.Dispose();
                else
                {
                    // Do not dispose a token source while its cancellation callbacks are still running.
                    _ = running.Dispatch.ContinueWith(task =>
                    {
                        _ = task.Exception;
                        running.Source.Dispose();
                    }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
                }
            }
        }
    }
}
