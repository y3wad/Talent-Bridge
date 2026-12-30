using backend.Auth;
using backend.Challenges;
using backend.Common;
using backend.Students;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

/// <summary>Challenge categories (majors). Everyone signed in can read them; Admins add and rename them.</summary>
[ApiController]
[Route("api/categories")]
[Authorize]
public class CategoriesController(CategoryService categories) : ControllerBase
{
    /// <summary>Every category (D34), by name. Challenges and majors are classified with them.</summary>
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await categories.ListAsync(ct));

    /// <summary>Admin: adds a category. 409 when the name exists, whatever its capital letters.</summary>
    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create(CategoryRequest request, CancellationToken ct) =>
        this.ToActionResult(await categories.CreateAsync(request, ct), c => StatusCode(StatusCodes.Status201Created, c));

    /// <summary>Admin: renames a category. Challenges and majors that use it keep it.</summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Rename(int id, CategoryRequest request, CancellationToken ct) =>
        this.ToActionResult(await categories.RenameAsync(id, request, ct), Ok);
}

/// <summary>
/// The shared list of skills. It starts with common skills of every field; a challenge that names a new one adds it (D35, D102).
/// </summary>
[ApiController]
[Route("api/skills")]
[Authorize]
public class SkillsController(SkillService skills, ViewerResolver viewers) : ViewerController(viewers)
{
    /// <summary>
    /// Skills to pick, in alphabetical order: at most 50, so narrow them with <paramref name="search"/>, a part of the name.
    /// Students get the skills of a challenge once it has opened. With <paramref name="inUse"/> only the skills that open
    /// challenges you may see ask for, at most 500: for a filter.
    /// </summary>
    [HttpGet]
    public Task<IActionResult> List([FromQuery] string? search, [FromQuery] bool inUse, CancellationToken ct) =>
        WithViewer(async v => Ok((await skills.ListAsync(v, search, inUse, ct)).Select(s => new { s.Id, s.Name })), ct);
}
