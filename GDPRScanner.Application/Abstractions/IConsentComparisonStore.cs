using GDPRScanner.Application.Models;
using GDPRScanner.Shared.Responses;
using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Application.Abstractions
{

    // Abstraction for storing and retrieving the results of consent comparison scenarios
    public interface IConsentComparisonStore
    {
        Task SaveAsync(
            Guid scanId,
            AcceptScenarioResult result,
            CancellationToken cancellationToken = default);

        Task<AcceptScenarioResult?> GetAcceptResultAsync(
            Guid scanId,
            CancellationToken cancellationToken = default);

        ConsentComparisonResponse? Get(Guid scanId);

        void Save(ConsentComparisonResponse result);
    }
}
