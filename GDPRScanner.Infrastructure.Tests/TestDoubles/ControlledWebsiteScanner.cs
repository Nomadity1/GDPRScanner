using GDPRScanner.Application.Abstractions;

namespace GDPRScanner.Infrastructure.Tests.TestDoubles;

// A test double for IWebsiteScanner that does not access real websites.
// It signals when scanning starts and waits for the test to call
// Complete() or Fail(), allowing tests to verify the worker's status transitions.


public class ControlledWebsiteScanner : IWebsiteScanner
{
    // Signals when the worker has called the scanner.
    private readonly TaskCompletionSource<bool> _started =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    // Keeps the scan waiting until the test allows it to finish.
    private readonly TaskCompletionSource<bool> _completion =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    // The test can await this task to know that scanning has started.
    public Task Started => _started.Task;

    public async Task ScanAsync(
        string url,
        CancellationToken cancellationToken = default)
    {
        // Tell the test that the scanner has started.
        _started.TrySetResult(true);

        // Wait until the test completes or fails the scan,
        // or until cancellation is requested.
        await _completion.Task.WaitAsync(cancellationToken);
    }

    public void Complete()
    {
        // Allow the scan to finish successfully.
        _completion.TrySetResult(true);
    }

    public void Fail()
    {
        // Simulate a failure inside the scanner.
        _completion.TrySetException(
            new InvalidOperationException("Simulated scanner failure."));
    }
}