using GDPRScanner.Domain.Enums.PrivacyPolicies;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Models.PrivacyPolicy;
using GDPRScanner.Application.Models.Scanning;
using GDPRScanner.Application.Abstractions.Scanning;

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

    private AcceptScanResult? _acceptResult;

    // The test can await this task to know that scanning has started.
    public Task Started => _started.Task;

    public async Task<WebsiteScanResult> ScanAsync(
        Guid scanId,
        string url,
        CancellationToken cancellationToken = default)
    {


        // Tell the test that the worker has started scanning.
        _started.TrySetResult(true);

        // Keep the fake scan running until the test calls Complete or Fail.
        await _completion.Task.WaitAsync(cancellationToken);

        return new WebsiteScanResult
        {
            ScanId = scanId,
            PrivacyPolicyObservation = new GDPRScanner.Domain.Entities.PrivacyPolicies.PrivacyPolicyObservation(
                GDPRScanner.Domain.Enums.PrivacyPolicies.PolicyDetectionStatus.NotDetected, true)
            { ScanId = scanId, SourcePageUrl = url },
            SourcePageUrl = url,
            AcceptResult = _acceptResult,
            PolicyLinkCandidates =
                Array.Empty<PrivacyPolicyLinkCandidate>()
        };
    }

    public void Complete(AcceptScanResult? acceptResult = null)
    {
        _acceptResult = acceptResult;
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