using GDPRScanner.Application.Models;
using GDPRScanner.Shared.Responses;
using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Application.Abstractions
{
    // Abstraction for storing and retrieving the raw results of an accept consent scenario
    public interface IAcceptResultStore
    {
        Task SaveAsync(
            Guid scanId,
            AcceptScenarioResult result,
            CancellationToken cancellationToken = default);

        Task<AcceptScenarioResult?> GetAsync(
            Guid scanId,
            CancellationToken cancellationToken = default);
    }
}
