using backend.Universities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

[ApiController]
[Route("api/universities")]
public class UniversitiesController(UniversityService universities) : ControllerBase
{
    /// <summary>
    /// Anyone: the university pick list for registration (flow 1) and ID applications (flow 9). With <c>search</c>,
    /// only universities whose name contains every typed word, names starting with the text first. When nothing
    /// matches, the applicant keeps the typed name (<c>newUniversityName</c>).
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Search([FromQuery] string? search, [FromQuery] int? limit, CancellationToken ct) =>
        Ok(await universities.SearchAsync(search, limit, ct));
}
