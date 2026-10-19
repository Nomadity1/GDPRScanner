using GDPRScanner.Application.Abstractions;
using GDPRScanner.Shared.Responses;
using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers
{
    [ApiController]
    [Route("api/scans/{scanId:guid}/consent-comparison")]
    public sealed class ConsentComparisonController : ControllerBase
    {
        private readonly IConsentComparisonStore _store;

        public ConsentComparisonController(IConsentComparisonStore store)
        {
            _store = store;
        }

        [HttpGet]
        public async Task<ActionResult<ConsentComparisonResponse>> GetAcceptResultAsync(Guid scanId)
        {
            var result = await _store.GetAcceptResultAsync(scanId);

            if (result is null)
            {
                return NotFound(new
                {
                    message = "Consent comparison is not available."
                });
            }

            return Ok(result);
        }
    }
}
