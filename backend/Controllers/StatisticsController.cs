using backend.Common;
using backend.Statistics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

/// <summary>The numbers on every home page (D105, UC59).</summary>
[ApiController]
[Route("api/statistics")]
[Authorize]
public class StatisticsController(StatisticsService statistics, ViewerResolver viewers) : ViewerController(viewers)
{
    /// <summary>Your numbers, by role: only that part of the answer is filled, and it counts only what you may see. Kept for one minute.</summary>
    [HttpGet]
    [ProducesResponseType<StatisticsResponse>(StatusCodes.Status200OK)]
    public Task<IActionResult> Get(CancellationToken ct) => WithViewer(async v => Ok(await statistics.GetAsync(v, ct)), ct);
}
