using backend.Ai;
using backend.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

/// <summary>Admin tools for the text AI service (D58).</summary>
[ApiController]
[Route("api/ai")]
[Authorize(Roles = Roles.Admin)]
public class AiController(AiIndexSync sync) : ControllerBase
{
    /// <summary>
    /// Sends the text AI every published challenge it has no stored vector for, for example after it was reinstalled.
    /// The backend also does this at startup and every few hours. Answers 503 when the service cannot be reached.
    /// </summary>
    [HttpPost("index-sync")]
    public async Task<IActionResult> IndexSync(CancellationToken ct)
    {
        var report = await sync.RunAsync(ct);
        return report.Available ? Ok(report) : StatusCode(StatusCodes.Status503ServiceUnavailable, report);
    }
}
