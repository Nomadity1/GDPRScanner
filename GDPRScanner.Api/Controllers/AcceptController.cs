
using GDPRScanner.Application.Abstractions.Consent;
using GDPRScanner.Application.Models.Consent;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers;

[ApiController]
[Route("api/scans/{scanId:guid}/accept")]
public sealed class AcceptController : ControllerBase
{
    private readonly IAcceptResultStore _store;

    public AcceptController(IAcceptResultStore store)
    {
        _store = store;
    }

    // Retrieves the saved result of the Accept consent scenario
    // Does not start a new scan or click the Accept button again
    
    [HttpGet]
    public async Task<ActionResult<AcceptScenarioResult>> GetAsync(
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
                message = "Accept scenario result is not available yet."
            });
        }

        return Ok(result);
    }
}
