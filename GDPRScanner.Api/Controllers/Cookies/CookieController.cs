using GDPRScanner.Shared.Responses.Cookies;
using GDPRScanner.Shared.DTOs.Cookies;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Application.Services.Cookies;
using GDPRScanner.Application.Abstractions.Scanning;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers.Cookies;

[ApiController]
[Route("api/scans/{scanId:guid}/cookies")]
public sealed class CookieController(
    CookieResultService results,
    IScanStateStore scanStateStore) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(
        typeof(CookieObservationsResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CookieObservationsResponse>> Get(
        Guid scanId,
        CancellationToken cancellationToken)
    {
        var scan = scanStateStore.Get(scanId);

        if (scan is null)
        {
            return NotFound(new
            {
                message = "Scan not found."
            });
        }

        var observations = await results.GetAsync(
            scanId,
            cancellationToken);

        return Ok(new CookieObservationsResponse
        {
            ScanId = scanId,

            Observations = observations.Select(cookie =>
                new CookieObservationDto
                {
                    Id = cookie.Id,
                    Name = cookie.Name,
                    Domain = cookie.Domain,
                    Path = cookie.Path,
                    Secure = cookie.Secure,
                    HttpOnly = cookie.HttpOnly,
                    SameSite = cookie.SameSite,
                    ExpiresAtUtc = cookie.ExpiresAtUtc,
                    ConsentState = cookie.ConsentState.ToString(),
                    PartyType = cookie.PartyType.ToString()
                }).ToArray()
        });
    }
}