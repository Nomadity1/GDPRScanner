<<<<<<<< HEAD:GDPRScanner.Infrastructure/Storage/InMemoryAcceptResultStore.cs
﻿using GDPRScanner.Application.Abstractions;
using GDPRScanner.Application.Models;
========
using GDPRScanner.Application.Models.Consent;
using GDPRScanner.Application.Abstractions.Consent;
using System;
>>>>>>>> main:GDPRScanner.Infrastructure/Storage/Consent/InMemoryConsentComparisonStore.cs
using System.Collections.Concurrent;

namespace GDPRScanner.Infrastructure.Storage.Consent
{
    // Component to temporarily store and retrieve the raw results of an accept consent scenario in memory
    public sealed class InMemoryAcceptResultStore : IAcceptResultStore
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

        public Task<AcceptScenarioResult?> GetAsync(
            Guid scanId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            _results.TryGetValue(scanId, out var result);

            return Task.FromResult(result);
        }
    }
}
