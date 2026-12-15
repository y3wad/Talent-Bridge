using System.Security.Claims;
using backend.Auth;
using backend.Data;
using backend.Models;
using Microsoft.EntityFrameworkCore;

namespace backend.Common;

/// <summary>The signed-in user, with the organization (students, representatives, evaluators) or Admin id they act for.</summary>
public record Viewer(string Email, AccountRole Role, int? OrganizationId, int? AdminId)
{
    public bool IsAdmin => Role == AccountRole.Admin;
    public bool IsPoster => Role is AccountRole.Representative or AccountRole.Evaluator;
}

public class ViewerResolver(AppDbContext db)
{
    /// <summary>Loads the viewer's profile. Null if the token's account has no matching profile.</summary>
    public async Task<Viewer?> ResolveAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        var email = user.FindFirstValue(AuthClaims.Email);
        if (email is null || !Enum.TryParse<AccountRole>(user.FindFirstValue(AuthClaims.Role), out var role))
            return null;

        return role switch
        {
            AccountRole.Student => await db.Students.Where(s => s.Email == email)
                .Select(s => new Viewer(email, role, s.OrganizationId, null)).FirstOrDefaultAsync(ct),
            AccountRole.Representative => await db.Representatives.Where(r => r.Email == email)
                .Select(r => new Viewer(email, role, r.OrganizationId, null)).FirstOrDefaultAsync(ct),
            AccountRole.Evaluator => await db.Evaluators.Where(e => e.Email == email)
                .Select(e => new Viewer(email, role, e.OrganizationId, null)).FirstOrDefaultAsync(ct),
            AccountRole.Admin => await db.Admins.Where(a => a.Email == email)
                .Select(a => new Viewer(email, role, null, a.Id)).FirstOrDefaultAsync(ct),
            _ => null
        };
    }
}
