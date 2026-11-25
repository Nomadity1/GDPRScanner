using System.Diagnostics;
using GDPRScanner.Application.Abstractions.PrivacyPolicy;
using GDPRScanner.Application.Models.PrivacyPolicy;
using GDPRScanner.Domain.Entities.PrivacyPolicies;
using GDPRScanner.Domain.Enums.PrivacyPolicies;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning.PrivacyPolicy;

// Read-only retries allow script-rendered footer links to appear without clicking consent controls.
internal sealed class PrivacyPolicyLinkDiscovery(
    IPrivacyPolicyLocator locator, TimeSpan? discoveryWindow = null)
{
    private readonly TimeSpan _window = discoveryWindow ?? TimeSpan.FromSeconds(5);

    internal async Task<(PrivacyPolicyLinkCandidate[] Candidates, PrivacyPolicyObservation Observation)> FindAsync(
        IPage page, Guid scanId, string sourcePageUrl, CancellationToken token)
    {
        var timer = Stopwatch.StartNew();
        while (true)
        {
            token.ThrowIfCancellationRequested();
            LinkSnapshot snapshot;
            try
            {
                snapshot = await page.EvaluateAsync<LinkSnapshot>("""
                    () => {
                        const text = (document.body?.innerText || '').trim();
                        return {
                            Candidates: Array.from(document.querySelectorAll('a[href]'))
                                .map(element => ({
                                    Href: element.getAttribute('href') || '',
                                    LinkText: (element.innerText || '').trim()
                                }))
                                .filter(candidate => candidate.Href.trim().length > 0),
                            AccessCheck: text.length < 2000 &&
                                /^(verifying your browser|checking your browser|please verify (?:that )?you are human)/i.test(text)
                        };
                    }
                    """).WaitAsync(token);
            }
            catch (PlaywrightException exception) when (
                !page.IsClosed && exception.Message.Contains("Execution context was destroyed", StringComparison.OrdinalIgnoreCase))
            {
                // A normal script-driven navigation can replace the document during a read.
                if (timer.Elapsed >= _window)
                    return ([], Unavailable(scanId, sourcePageUrl,
                        "The page was still changing while privacy-policy links were checked."));
                await DelayAsync(timer, token);
                continue;
            }

            var observation = snapshot.AccessCheck
                ? Unavailable(scanId, sourcePageUrl,
                    "The website was still verifying browser access, so privacy-policy links could not be checked.")
                : locator.Locate(scanId, sourcePageUrl, snapshot.Candidates);
            if (observation.DetectionStatus == PolicyDetectionStatus.Found || timer.Elapsed >= _window)
                return (snapshot.Candidates, observation);
            await DelayAsync(timer, token);
        }
    }

    private async Task DelayAsync(Stopwatch timer, CancellationToken token)
    {
        var remaining = _window - timer.Elapsed;
        if (remaining > TimeSpan.Zero)
            await Task.Delay(remaining < TimeSpan.FromMilliseconds(200) ? remaining : TimeSpan.FromMilliseconds(200), token);
    }

    private static PrivacyPolicyObservation Unavailable(Guid scanId, string sourcePageUrl, string message) =>
        new(PolicyDetectionStatus.CouldNotCheck, searchCompleted: false, errorMessage: message)
        {
            ScanId = scanId,
            SourcePageUrl = sourcePageUrl
        };

    private sealed class LinkSnapshot
    {
        public PrivacyPolicyLinkCandidate[] Candidates { get; init; } = [];
        public bool AccessCheck { get; init; }
    }
}
