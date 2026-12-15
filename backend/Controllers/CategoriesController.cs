using backend.Auth;
using backend.Challenges;
using backend.Common;
using backend.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace backend.Controllers;

/// <summary>Challenge categories (majors). Everyone signed in can read them; Admins add and rename them.</summary>
[ApiController]
[Route("api/categories")]
[Authorize]
public class CategoriesController(CategoryService categories) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await categories.ListAsync(ct));

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create(CategoryRequest request, CancellationToken ct) =>
        this.ToActionResult(await categories.CreateAsync(request, ct), c => StatusCode(StatusCodes.Status201Created, c));

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Rename(int id, CategoryRequest request, CancellationToken ct) =>
        this.ToActionResult(await categories.RenameAsync(id, request, ct), Ok);
}

/// <summary>The shared skills list, for suggestions while typing. Skills are created when a challenge names a new one.</summary>
[ApiController]
[Route("api/skills")]
[Authorize]
public class SkillsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? search, CancellationToken ct)
    {
        var skills = db.Skills.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            skills = skills.Where(s => s.Name.ToLower().Contains(term));
        }
        return Ok(await skills.OrderBy(s => s.Name).Take(50).Select(s => new { s.Id, s.Name }).ToListAsync(ct));
    }
}
