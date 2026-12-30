using backend.Challenges;
using backend.Common;
using backend.Data;
using backend.Models;
using backend.Organizations;
using Microsoft.EntityFrameworkCore;

namespace backend.Students;

/// <summary>
/// The shared list of skills (D35, D102). It starts with <see cref="SkillCatalog"/>; challenges add to it. Students get a
/// challenge's new skill only once the challenge has opened, so that what a check refuses never reaches them.
/// </summary>
public class SkillService(AppDbContext db, ChallengeService challenges)
{
    private const int ListLimit = 50, InUseLimit = 500;

    public Task<List<Skill>> ListAsync(Viewer viewer, string? search, bool inUse, CancellationToken ct)
    {
        var skills = viewer.Role == AccountRole.Student ? ForStudents() : db.Skills.AsNoTracking();
        if (inUse)
        {
            var asked = challenges.BrowsableBy(viewer).Where(c => c.Status == ChallengeStatus.Open).SelectMany(c => c.RequiredSkills).Select(s => s.SkillId);
            skills = skills.Where(s => asked.Contains(s.Id));
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            skills = skills.Where(s => s.Name.ToLower().Contains(term));
        }
        return skills.OrderBy(s => s.Name).Take(inUse ? InUseLimit : ListLimit).ToListAsync(ct);
    }

    /// <summary>The skills a student can pick.</summary>
    public IQueryable<Skill> ForStudents() => db.Skills.AsNoTracking().Where(s =>
        SkillCatalog.AllInLowerCase.Contains(s.Name.ToLower())
        || db.ChallengeSkills.Any(c => c.SkillId == s.Id && (c.Challenge.Status == ChallengeStatus.Open || c.Challenge.Status == ChallengeStatus.Closed)));
}

/// <summary>
/// A student's own profile, skills and setup walkthrough (D12, D102). Nobody else sees the skills; they go to the text AI,
/// which recommends challenges.
/// </summary>
public class StudentProfileService(AppDbContext db, ChallengeService challenges, SkillService skills)
{
    public async Task<StudentProfileResponse> GetAsync(Viewer student, CancellationToken ct)
    {
        var email = student.Email;
        var profile = await db.Students.AsNoTracking().Where(s => s.Email == email)
            .Select(s => new StudentProfileResponse(s.Email, s.FullName, new OrganizationRef(s.University.Id, s.University.Name),
                s.Major == null ? null : new MajorRef(s.Major.Id, s.Major.Name),
                s.Major == null ? null : new Support.CollegeRef(s.Major.College.Id, s.Major.College.Name),
                s.Major == null, s.Skills.OrderBy(x => x.Skill.Name).Select(x => x.Skill.Name).ToList(), s.ProfileSetupCompleted))
            .FirstAsync(ct);
        return profile.MayChooseMajor && await db.HasCheckedMajorAsync(email, ct) ? profile with { MayChooseMajor = false } : profile;
    }

    /// <summary>Replaces the student's skills. Only skills of the list are accepted; a student cannot add new ones to it.</summary>
    public async Task<ServiceResult<StudentProfileResponse>> SetSkillsAsync(Viewer student, StudentSkillsRequest request, CancellationToken ct)
    {
        var names = request.Skills.Where(name => !string.IsNullOrWhiteSpace(name)).Select(SkillText.Clean)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var lowered = names.Select(name => name.ToLowerInvariant()).ToList();
        var email = student.Email;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Held, so that two requests of the same student follow one another. The skills are read after that.
        var profile = await db.Students.FromSqlInterpolated($"SELECT * FROM \"Students\" WHERE \"Email\" = {email} FOR UPDATE").SingleAsync(ct);
        await db.Entry(profile).Collection(s => s.Skills).Query().Include(s => s.Skill).LoadAsync(ct);

        // What the student has already may stay, also when the list no longer offers it.
        var wanted = profile.Skills.Where(s => lowered.Contains(s.Skill.Name.ToLowerInvariant())).Select(s => (s.Skill.Id, s.Skill.Name)).ToList();
        wanted = [.. wanted, .. (await skills.ForStudents().Where(s => lowered.Contains(s.Name.ToLower())).ToListAsync(ct))
            .Where(s => wanted.All(w => w.Id != s.Id)).Select(s => (s.Id, s.Name))];
        if (names.FirstOrDefault(name => !wanted.Any(w => w.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) is { } unknown)
            return ServiceResult<StudentProfileResponse>.Fail(ServiceError.Validation, $"“{unknown}” is not in the list of skills.");

        foreach (var gone in profile.Skills.Where(s => wanted.All(w => w.Id != s.SkillId)).ToList())
            profile.Skills.Remove(gone);
        foreach (var (id, _) in wanted.Where(w => profile.Skills.All(s => s.SkillId != w.Id)).ToList())
            profile.Skills.Add(new StudentSkill { SkillId = id });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(student, ct);
    }

    /// <summary>
    /// Skills to pick, the student's own left out: first those that open challenges of the student's field ask for, the most
    /// wanted first, then common ones of the field. Without a field, all open challenges and the skills for everybody count.
    /// </summary>
    public async Task<IReadOnlyList<string>> SuggestAsync(Viewer student, CancellationToken ct)
    {
        var email = student.Email;
        var profile = await db.Students.AsNoTracking().Where(s => s.Email == email)
            .Select(s => new { CategoryId = s.Major == null ? null : s.Major.CategoryId,
                Field = s.Major == null ? null : s.Major.Category != null ? s.Major.Category.Name : s.Major.Name,
                Skills = s.Skills.Select(x => x.Skill.Name).ToList() })
            .FirstAsync(ct);

        var open = challenges.BrowsableBy(student);
        if (profile.CategoryId is { } field)
            open = open.Where(c => c.Categories.Any(x => x.CategoryId == field));
        var asked = await open.SelectMany(c => c.RequiredSkills).GroupBy(s => s.Skill.Name)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => g.Key)
            .Take(StudentLimits.Suggestions + profile.Skills.Count).ToListAsync(ct);
        var common = SkillCatalog.ByField.GetValueOrDefault(profile.Field ?? "", SkillCatalog.General);
        return asked.Concat(common).Except(profile.Skills, StringComparer.OrdinalIgnoreCase).Take(StudentLimits.Suggestions).ToList();
    }

    /// <summary>Ends the walkthrough. Again is no error.</summary>
    public async Task<ServiceResult<StudentProfileResponse>> FinishSetupAsync(Viewer student, CancellationToken ct)
    {
        var email = student.Email;
        if (!await db.StudentSkills.AnyAsync(s => s.StudentEmail == email, ct))
            return ServiceResult<StudentProfileResponse>.Fail(ServiceError.Validation, "Choose at least one skill first.");
        await db.Students.Where(s => s.Email == email).ExecuteUpdateAsync(s => s.SetProperty(x => x.ProfileSetupCompleted, true), ct);
        return await GetAsync(student, ct);
    }
}
