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

    /// <summary>
    /// Manages and reviews a challenge of this organization and college (D64): its representatives and evaluators; for
    /// a university's challenge, only those of its college, and the lead.
    /// </summary>
    public bool ManagesChallenge(int organizationId, int? collegeId) =>
        IsPoster && OrganizationId == organizationId && (collegeId is null || IsLead || CollegeId == collegeId);

    /// <summary>Representatives and evaluators: the organization's type.</summary>
    public OrganizationType? OrganizationType { get; init; }

    /// <summary>Representatives only: the university's lead representative (D55).</summary>
    public bool IsLead { get; init; }

    /// <summary>Representatives and evaluators: the university college they belong to (D55, D64).</summary>
    public int? CollegeId { get; init; }

    /// <summary>Representative id, for representatives.</summary>
    public int? RepresentativeId { get; init; }
}

public class ViewerResolver(AppDbContext db)
{
    /// <summary>Loads the viewer's profile. Null if the token's account has no matching profile.</summary>
    public async Task<Viewer?> ResolveAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        var email = user.FindFirstValue(AuthClaims.Email);
        if (email is null || !Enum.TryParse<AccountRole>(user.FindFirstValue(AuthClaims.Role), out var role))
            return null;
        return await ResolveAsync(email, role, ct);
    }

    /// <summary>Loads the profile of <paramref name="email"/> in <paramref name="role"/>. Null if it has none.</summary>
    public async Task<Viewer?> ResolveAsync(string email, AccountRole role, CancellationToken ct) =>
        role switch
        {
            AccountRole.Student => await db.Students.AsNoTracking().Where(s => s.Email == email)
                .Select(s => new Viewer(email, role, s.OrganizationId, null)).FirstOrDefaultAsync(ct),
            AccountRole.Representative => await db.Representatives.AsNoTracking().Where(r => r.Email == email)
                .Select(r => new Viewer(email, role, r.OrganizationId, null)
                {
                    OrganizationType = r.Organization.Type,
                    IsLead = r.IsLead,
                    CollegeId = r.CollegeId,
                    RepresentativeId = r.Id
                }).FirstOrDefaultAsync(ct),
            AccountRole.Evaluator => await db.Evaluators.AsNoTracking().Where(e => e.Email == email)
                .Select(e => new Viewer(email, role, e.OrganizationId, null)
                {
                    OrganizationType = e.Organization.Type,
                    CollegeId = e.CollegeId
                }).FirstOrDefaultAsync(ct),
            AccountRole.Admin => await db.Admins.AsNoTracking().Where(a => a.Email == email)
                .Select(a => new Viewer(email, role, null, a.Id)).FirstOrDefaultAsync(ct),
            _ => null
        };
}
