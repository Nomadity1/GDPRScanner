using GDPRScanner.Shared.Responses.Network;
using GDPRScanner.Shared.DTOs.Network;
using GDPRScanner.Domain.Enums.Consent;
using GDPRScanner.Application.Services.Network;
using GDPRScanner.Application.Abstractions.Scanning;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers.Network;

[ApiController]
[Route("api/scans/{scanId:guid}/network")]
public sealed class NetworkController(
    NetworkResultService results,
    IScanStateStore scanStateStore) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(
        typeof(NetworkObservationsResponse),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NetworkObservationsResponse>> Get(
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

        return Ok(new NetworkObservationsResponse
        {
            ScanId = scanId,

            Observations = observations.Select(request =>
                new NetworkRequestObservationDto
                {
                    Id = request.Id,
                    RequestUrl = request.RequestUrl,
                    Domain = request.Domain,
                    ResourceType = request.ResourceType,
                    ConsentState = request.ConsentState.ToString(),
                    PartyType = request.PartyType.ToString(),
                    OccurrenceCount = request.OccurrenceCount
                }).ToArray()
        });
    }
}