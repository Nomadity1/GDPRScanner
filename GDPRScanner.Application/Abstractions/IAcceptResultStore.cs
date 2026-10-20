<<<<<<<< HEAD:GDPRScanner.Application/Abstractions/IAcceptResultStore.cs
﻿using GDPRScanner.Application.Models;
using GDPRScanner.Shared.Responses;
========
using GDPRScanner.Application.Models.Consent;
>>>>>>>> main:GDPRScanner.Application/Abstractions/Consent/IConsentComparisonStore.cs
using System;
using System.Collections.Generic;
using System.Text;

namespace GDPRScanner.Application.Abstractions.Consent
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
