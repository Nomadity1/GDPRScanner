using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Shared.Responses.Consent;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers.Consent;

[ApiController]
[Route("api/scans/{scanId:guid}/consent-comparison")]
public sealed class ConsentComparisonController : ControllerBase
{
    private readonly IConsentComparisonResultStore _store;

    public ConsentComparisonController(
        IConsentComparisonResultStore store)
    {
        _store = store;
    }

    [HttpGet]
    public async Task<ActionResult<ConsentComparisonResponse>>
        GetConsentComparisonAsync(
            Guid scanId,
            CancellationToken cancellationToken)
    {
        var result = await _store.GetAsync(
            scanId,
            cancellationToken);

        if (result is null)
        {
            return NotFound(new
            {
                message = "Consent comparison is not available yet."
            });
        }

        var response = new ConsentComparisonResponse
        {
            ScanId = scanId,

            AcceptClicked = result.AcceptClicked,
            AcceptErrorMessage = result.AcceptErrorMessage,

            BeforeConsentCookieCount = result.BeforeConsentCookieCount,
            RejectedCookieCount = result.RejectedCookieCount,
            AcceptedCookieCount = result.AcceptedCookieCount,

            CookiesAddedAfterAccept = result.CookiesAddedAfterAccept,
            CookiesRemovedAfterAccept = result.CookiesRemovedAfterAccept,
            CookiesUnchangedAfterAccept = result.CookiesUnchangedAfterAccept,

            RequestsAddedAfterAccept = result.RequestsAddedAfterAccept,
            RequestsRemovedAfterAccept = result.RequestsRemovedAfterAccept
        };

        return Ok(response);
    }
}