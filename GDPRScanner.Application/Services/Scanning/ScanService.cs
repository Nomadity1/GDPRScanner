using GDPRScanner.Domain.Entities.Scanning;
using GDPRScanner.Application.Models.Scanning;
using GDPRScanner.Application.Abstractions.Scanning;
using GDPRScanner.Shared.Enums;

namespace GDPRScanner.Application.Services.Scanning
{
    // ScanService orchestrates the scans through four main tasks:
    // 1. Receive and validate URL 
    // 2. Create scan runtime context 
    // 3. Perform scan - later through different contexts
    //      (e.g. policy-context) and separated services
    //      (e.g. policy-service)
    // 4. Update scan state and return result
    public class ScanService
    {
        // Injecting interfaces for website scanning and scan state storage
        private readonly IScanStateStore _scanStateStore; // Stores the state of scans
        private readonly IScanQueue _scanQueue; // Manages the queue of scans
        private readonly ScanCancellationService _cancellation;
        public ScanService(IScanStateStore scanStateStore, IScanQueue scanQueue,
            ScanCancellationService? cancellation = null)
        {
            _scanStateStore = scanStateStore;
            _scanQueue = scanQueue;
            _cancellation = cancellation ?? new ScanCancellationService(scanStateStore, scanQueue);
        }

        // 1. Receive and validate URL
        public async Task<ScanResult> StartScanAsync(string url, 
            CancellationToken cancellationToken = default) 
        {
            // Cancel if the operation is cancelled
            cancellationToken.ThrowIfCancellationRequested();

            // Check if the URL is null or empty
            if (string.IsNullOrWhiteSpace(url))
                throw new ArgumentException("URL is required.", nameof(url));

            // Check if the URL is a valid and follows valid protocols (HTTP or HTTPS)
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || 
                (uri.Scheme != Uri.UriSchemeHttp && 
                uri.Scheme != Uri.UriSchemeHttps))
                throw new ArgumentException("Only HTTP and HTTPS URLs are allowed.", 
                    nameof(url));

            // Create unique ScanId 
            var scanId = Guid.NewGuid();

            // Create initial state
            var state = new ScanState
            {
                Id = scanId,
                Url = url,
                Status = ScanStatus.Queued,
                CreatedAtUtc = DateTime.UtcNow
            };

            

            // Store state in memory
            _scanStateStore.Add(state);

            //ScanJob is an object that will be added to the queue for processing.
            //It contains the ScanId and the URL to be scanned.

            var job = new ScanJob(scanId, state.Url); // Add target.Url later! 

            try
            {
                // Wait for the queue to accept the job
                // We are NOT waiting for the scan to complete
                await _scanQueue.EnqueueAsync(job, cancellationToken);
            }
            catch (Exception)
            {
                // The queuing failed or was cancelled
                // The job should therefore not remain as Queued
                state.Status = ScanStatus.Failed;
                state.ErrorMessage = "The scan could not be queued.";

                _scanStateStore.Update(state);

                // Propagate the error to the API's error handling
                // Do not return a successful start receipt
                throw;
            }

            // Return a start receipt
            // Queued indicates that the job was accepted into the queue
            // The worker may have already started when the frontend receives the response
            return new ScanResult
            {
                ScanId = scanId,
                Url = state.Url,
                Status = ScanStatus.Queued,
                ErrorMessage = string.Empty
            };
        }

        // Request cancellation of the scan itself, not just the caller's HTTP request.
        public ScanState? CancelScan(Guid scanId) => _cancellation.RequestCancellation(scanId);

        // 2.  Retrieve the current status of an existing scan
        public ScanResult? GetScanStatus(Guid scanId)
        {
            // Find the scan in the shared in-memory store.
            var state = _scanStateStore.Get(scanId);

            // Return null when the scan does not exist.
            // The API will translate this into a 404 response.
            if (state is null)
            {
                return null;
            }

            // Return a snapshot of the scan's current status.
            return new ScanResult
            {
                ScanId = state.Id,
                Url = state.Url,
                Status = state.Status,
                Phase = state.Phase,
                StartedAtUtc = state.StartedAtUtc,
                CompletedAtUtc = state.CompletedAtUtc,
                Revision = state.Revision,
                ErrorMessage = state.ErrorMessage ?? string.Empty
            };
        }
    }
}