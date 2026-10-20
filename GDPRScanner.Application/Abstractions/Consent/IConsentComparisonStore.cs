using GDPRScanner.Application.Models.Consent;
using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Application.Abstractions.Consent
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
    }
}
