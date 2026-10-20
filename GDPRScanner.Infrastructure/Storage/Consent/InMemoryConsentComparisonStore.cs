using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Abstractions.Consent;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Infrastructure.Storage.Consent
{
    // Component to store and retrieve the results of consent comparison scenarios in memory
    public sealed class InMemoryConsentComparisonStore
        : IConsentComparisonStore
    {
        private readonly ConcurrentDictionary<Guid, AcceptScenarioResult>
            _results = new();

        public Task SaveAsync(
            Guid scanId,
            AcceptScenarioResult result,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            _results[scanId] = result;

            return Task.CompletedTask;
        }

        public Task<AcceptScenarioResult?> GetAcceptResultAsync(
            Guid scanId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            _results.TryGetValue(scanId, out var result);

            return Task.FromResult(result);
        }
    }
}
