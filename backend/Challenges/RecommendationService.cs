using backend.Ai;
using backend.Common;
using backend.Data;
using backend.Models;
using Microsoft.EntityFrameworkCore;

namespace backend.Challenges;

/// <summary>
/// Flow 8: the AI service ranks the Open challenges the student may see, using the student's major, skills and the
/// categories of challenges their teams submitted to. Without the AI service, the newest visible challenges are returned.
/// </summary>
public class RecommendationService(AppDbContext db, ChallengeService challenges, IAiService ai)
{
    public const int Limit = 20;
    private const int MaxCandidates = 200;

    public async Task<RecommendationsResponse> GetAsync(Viewer student, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var candidates = await challenges.BrowsableBy(student)
            .Where(c => c.Status == ChallengeStatus.Open && c.Deadline > now)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => c.Id)
            .Take(MaxCandidates)
            .ToListAsync(ct);
        if (candidates.Count == 0)
            return new RecommendationsResponse("fallback", []);

        var profile = await db.Students.AsNoTracking()
            .Where(s => s.Email == student.Email)
            .Select(s => new { Major = s.Major == null ? null : s.Major.Category != null ? s.Major.Category.Name : s.Major.Name, Skills = s.Skills.Select(x => x.Skill.Name).ToList() })
            .FirstAsync(ct);
        var email = student.Email;
        var categories = await db.Submissions
            .Where(s => s.Members.Any(m => m.StudentEmail == email))
            .SelectMany(s => s.Challenge.Categories.Select(c => c.Category.Name))
            .Distinct()
            .ToListAsync(ct);

        var ranked = await ai.RecommendAsync(new RecommendRequest(profile.Major, profile.Skills, categories, candidates, Limit), ct);
        var allowed = candidates.ToHashSet();
        var ids = ranked?.Where(allowed.Contains).Distinct().Take(Limit).ToList();
        var source = ids is { Count: > 0 } ? "ai" : "fallback";
        ids = source == "ai" ? ids : candidates.Take(Limit).ToList();

        var items = await db.Challenges.AsNoTracking()
            .Where(c => ids!.Contains(c.Id))
            .Select(ChallengeService.Projection)
            .ToListAsync(ct);
        var order = ids!.Select((id, index) => (id, index)).ToDictionary(x => x.id, x => x.index);
        return new RecommendationsResponse(source,
            items.OrderBy(i => order[i.Id]).Select(i => ChallengeService.ForViewer(i, student)).ToList());
    }
}
