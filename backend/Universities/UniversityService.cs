using backend.Data;
using backend.Models;
using Microsoft.EntityFrameworkCore;

namespace backend.Universities;

/// <summary>One university in the pick list. Partners show their email domain, so students know to register with it.</summary>
public record UniversityOption(int Id, string Name, bool IsPartner, string? EmailDomain);

/// <summary>
/// The university list behind the registration and application forms (D53). As the student types, the list narrows
/// to universities whose name contains the text, ignoring case and extra spaces. When nothing matches, the form keeps
/// what was typed as the university name, as GitHub Education and Gemini student verification do.
/// </summary>
public class UniversityService(AppDbContext db)
{
    public const int DefaultLimit = 10;
    public const int MaxLimit = 50;

    public async Task<IReadOnlyList<UniversityOption>> SearchAsync(string? search, int? limit, CancellationToken ct)
    {
        var take = Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit);
        var query = db.Organizations.AsNoTracking().Where(o => o.Type == OrganizationType.University);

        var words = (search ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length > 0)
        {
            // Every typed word must appear in the name, so "jordan univ" finds "University of Jordan".
            foreach (var word in words)
            {
                var pattern = "%" + Escape(word) + "%";
                query = query.Where(o => EF.Functions.ILike(o.Name, pattern, "\\"));
            }
            // Names that start with the typed text come first.
            var prefix = Escape(string.Join(' ', words)) + "%";
            query = query.OrderBy(o => EF.Functions.ILike(o.Name, prefix, "\\") ? 0 : 1).ThenBy(o => o.Name);
        }
        else
        {
            query = query.OrderBy(o => o.Name);
        }

        return await query
            .Take(take)
            .Select(o => new UniversityOption(o.Id, o.Name, o.IsPartner, o.IsPartner ? o.EmailDomain : null))
            .ToListAsync(ct);
    }

    /// <summary>Makes % and _ in the typed text match literally.</summary>
    private static string Escape(string text) =>
        text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
