using System.Linq.Expressions;
using backend.Ai;
using backend.Common;
using backend.Data;
using backend.Models;
using backend.Notifications;
using backend.Students;
using backend.Support;
using Microsoft.EntityFrameworkCore;

namespace backend.Challenges;

/// <summary>Posting, editing, closing, browsing and moderating challenges (flows 3 and 10, UC7–UC10, UC35).</summary>
public class ChallengeService(AppDbContext db, IAiService ai, ILogger<ChallengeService> logger)
{
    private const string ReasonSeparator = "; ";

    // ---------- Visibility (D36, D40) ----------

    /// <summary>
    /// Challenges the viewer may open by id.
    /// Students: running challenges (Open, deadline not passed) that are Public or target their university, plus any
    /// Open, Closed or Archived challenge whose submissions recorded them as a member (reached from their profile, D40, D46).
    /// Representatives and evaluators: Open or Closed challenges that are Public or target their organization, plus
    /// every challenge of their own organization. Admins: all.
    /// </summary>
    public IQueryable<Challenge> VisibleTo(Viewer viewer)
    {
        var challenges = db.Challenges.AsNoTracking();
        if (viewer.IsAdmin)
            return challenges;

        var orgId = viewer.OrganizationId;
        if (viewer.Role == AccountRole.Student)
        {
            var now = DateTime.UtcNow;
            var afterSubmission = new[] { ChallengeStatus.Open, ChallengeStatus.Closed, ChallengeStatus.Archived };
            var email = viewer.Email;
            return challenges.Where(c =>
                (c.Status == ChallengeStatus.Open && c.Deadline > now
                    && (c.Visibility == ChallengeVisibility.Public || c.TargetUniversityId == orgId))
                || (afterSubmission.Contains(c.Status) && c.Submissions.Any(s => s.Members.Any(m => m.StudentEmail == email))));
        }

        var listed = new[] { ChallengeStatus.Open, ChallengeStatus.Closed };
        return challenges.Where(c =>
            (listed.Contains(c.Status) && (c.Visibility == ChallengeVisibility.Public || c.TargetUniversityId == orgId))
            || (viewer.IsPoster && c.PostedByOrganizationId == orgId));
    }

    /// <summary>
    /// What the viewer finds when browsing. Students see only running challenges for their audience: a challenge that
    /// is closed or past its deadline drops out, even for students who submitted to it (D40). Others: as <see cref="VisibleTo"/>.
    /// </summary>
    public IQueryable<Challenge> BrowsableBy(Viewer viewer)
    {
        if (viewer.Role != AccountRole.Student)
            return VisibleTo(viewer);

        var now = DateTime.UtcNow;
        var orgId = viewer.OrganizationId;
        return db.Challenges.AsNoTracking().Where(c =>
            c.Status == ChallengeStatus.Open && c.Deadline > now
            && (c.Visibility == ChallengeVisibility.Public || c.TargetUniversityId == orgId));
    }

    public async Task<ServiceResult<ChallengeResponse>> GetAsync(Viewer viewer, Guid id, CancellationToken ct)
    {
        var response = await VisibleTo(viewer).Where(c => c.Id == id).Select(Projection).FirstOrDefaultAsync(ct);
        return response is null
            ? ServiceResult<ChallengeResponse>.Fail(ServiceError.NotFound, "Challenge not found.")
            : ForViewer(response, viewer);
    }

    public async Task<PagedResponse<ChallengeResponse>> ListAsync(Viewer viewer, ChallengeQuery query, CancellationToken ct)
    {
        var challenges = BrowsableBy(viewer);

        if (query.Mine && viewer.IsPoster)
            challenges = challenges.Where(c => c.PostedByOrganizationId == viewer.OrganizationId);
        if (query.Status is { } status)
            challenges = challenges.Where(c => c.Status == status);
        if (query.Visibility is { } visibility)
            challenges = challenges.Where(c => c.Visibility == visibility);
        if (query.CategoryId is { } categoryId)
            challenges = challenges.Where(c => c.Categories.Any(x => x.CategoryId == categoryId));
        if (!string.IsNullOrWhiteSpace(query.Skill))
        {
            var skill = SkillText.Clean(query.Skill).ToLower();
            challenges = challenges.Where(c => c.RequiredSkills.Any(x => x.Skill.Name.ToLower() == skill));
        }
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = "%" + EscapeLike(query.Search.Trim()) + "%";
            challenges = challenges.Where(c =>
                EF.Functions.ILike(c.Title, pattern, @"\") || EF.Functions.ILike(c.Description, pattern, @"\")
                || EF.Functions.ILike(c.Goals, pattern, @"\"));
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, ChallengeLimits.MaxPageSize);
        var total = await challenges.CountAsync(ct);
        var items = await challenges
            .OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(Projection)
            .ToListAsync(ct);

        return new PagedResponse<ChallengeResponse>(items.Select(i => ForViewer(i, viewer)).ToList(), total, page, pageSize);
    }

    // ---------- Post, edit, close (flows 3 and 10) ----------

    public async Task<ServiceResult<ChallengeResponse>> CreateAsync(Viewer poster, ChallengeRequest request, CancellationToken ct)
    {
        if (!poster.IsPoster || poster.OrganizationId is null)
            return ServiceResult<ChallengeResponse>.Fail(ServiceError.Forbidden, "Only representatives and evaluators can post challenges.");

        var organization = await db.Organizations.FirstAsync(o => o.Id == poster.OrganizationId, ct);
        var target = await ResolveTargetAsync(organization, request, ct);
        if (!target.Succeeded)
            return ServiceResult<ChallengeResponse>.Fail(target.Error, target.Message!);
        var college = await ResolveCollegeAsync(poster, organization, request.CollegeId, null, ct);
        if (!college.Succeeded)
            return ServiceResult<ChallengeResponse>.Fail(college.Error, college.Message!);

        var deadline = ToUtc(request.Deadline!.Value);
        if (deadline <= DateTime.UtcNow)
            return ServiceResult<ChallengeResponse>.Fail(ServiceError.Validation, "The deadline must be in the future.");

        var skillNames = NormalizeSkillNames(request.Skills);
        if (!skillNames.Succeeded)
            return ServiceResult<ChallengeResponse>.Fail(skillNames.Error, skillNames.Message!);
        var lists = NormalizeTemplate(request);
        if (!lists.Succeeded)
            return ServiceResult<ChallengeResponse>.Fail(lists.Error, lists.Message!);

        var challenge = new Challenge
        {
            PostedByOrganizationId = organization.Id,
            PostedByEmail = poster.Email,
            TargetUniversityId = target.Value,
            CollegeId = college.Value,
            Deadline = deadline,
            Status = ChallengeStatus.Draft
        };
        ApplyTemplate(challenge, request, lists.Value!);
        db.Challenges.Add(challenge);
        await RunChecksAsync(challenge, skillNames.Value!, ct);
        await SaveWithSkillsAsync(challenge, skillNames.Value!, ct);

        return await GetAfterChangeAsync(challenge.Id, poster, ct);
    }

    public async Task<ServiceResult<ChallengeResponse>> UpdateAsync(Viewer editor, Guid id, ChallengeRequest request, CancellationToken ct)
    {
        var challenge = await db.Challenges
            .Include(c => c.PostedByOrganization)
            .Include(c => c.Categories)
            .Include(c => c.RequiredSkills)
            .FirstOrDefaultAsync(c => c.Id == id, ct);
        var denied = CheckCanManage(editor, challenge, adminMayChangeClosed: true);
        if (denied is not null)
            return ServiceResult<ChallengeResponse>.Fail(denied.Value.Error, denied.Value.Message);

        var target = await ResolveTargetAsync(challenge!.PostedByOrganization, request, ct);
        if (!target.Succeeded)
            return ServiceResult<ChallengeResponse>.Fail(target.Error, target.Message!);
        var college = await ResolveCollegeAsync(editor, challenge.PostedByOrganization, request.CollegeId, challenge.CollegeId, ct);
        if (!college.Succeeded)
            return ServiceResult<ChallengeResponse>.Fail(college.Error, college.Message!);

        var deadline = ToUtc(request.Deadline!.Value);
        if (deadline != challenge.Deadline && deadline <= DateTime.UtcNow)
            return ServiceResult<ChallengeResponse>.Fail(ServiceError.Validation, "The deadline must be in the future.");

        var skillNames = NormalizeSkillNames(request.Skills);
        if (!skillNames.Succeeded)
            return ServiceResult<ChallengeResponse>.Fail(skillNames.Error, skillNames.Message!);
        var lists = NormalizeTemplate(request);
        if (!lists.Succeeded)
            return ServiceResult<ChallengeResponse>.Fail(lists.Error, lists.Message!);

        ApplyTemplate(challenge, request, lists.Value!);
        challenge.TargetUniversityId = target.Value;
        challenge.CollegeId = college.Value;
        challenge.Deadline = deadline;
        if (editor.IsAdmin)
        {
            // Admins are trusted: no checks (D62). The AI service still gets the new text for recommendations.
            var opens = challenge.Status is ChallengeStatus.Blocked or ChallengeStatus.PendingReview;
            challenge.EditByAdmin(editor.AdminId!.Value);
            if (opens)
                await db.NotifyPosterAsync(challenge, NotificationKind.ChallengeOpened, ct);
            await SaveWithSkillsAsync(challenge, skillNames.Value!, ct);
            await ReindexAsync(challenge, skillNames.Value!, ct);
        }
        else
        {
            await RunChecksAsync(challenge, skillNames.Value!, ct);
            await SaveWithSkillsAsync(challenge, skillNames.Value!, ct);
        }

        return await GetAfterChangeAsync(challenge.Id, editor, ct);
    }

    /// <summary>
    /// Ends an open challenge early. A blocked one, or one that waits for a review, cannot be closed: everybody in a company or a
    /// university may read a closed Public challenge (D36), and nobody has approved its text (D118).
    /// </summary>
    public async Task<ServiceResult<ChallengeResponse>> CloseAsync(Viewer editor, Guid id, CancellationToken ct)
    {
        var challenge = await db.Challenges.FirstOrDefaultAsync(c => c.Id == id, ct);
        var denied = CheckCanManage(editor, challenge);
        if (denied is not null)
            return ServiceResult<ChallengeResponse>.Fail(denied.Value.Error, denied.Value.Message);

        if (challenge!.Status != ChallengeStatus.Open)
            return ServiceResult<ChallengeResponse>.Fail(ServiceError.Conflict, "Only an open challenge can be closed.");

        challenge.Close();
        if (challenge.Deadline > DateTime.UtcNow) // closed early; a deadline that passed is told by NotificationUpkeep
            await db.NotifySolutionsToScoreAsync(challenge, ct, closedBy: editor.Email);
        await db.SaveChangesAsync(ct);
        return await GetAfterChangeAsync(id, editor, ct);
    }

    /// <summary>The poster chooses the categories, for example when the classifier was unsure. Scores are cleared.</summary>
    public async Task<ServiceResult<ChallengeResponse>> SetCategoriesAsync(Viewer editor, Guid id, SetCategoriesRequest request, CancellationToken ct)
    {
        var challenge = await db.Challenges.Include(c => c.Categories).FirstOrDefaultAsync(c => c.Id == id, ct);
        var denied = CheckCanManage(editor, challenge, adminMayChangeClosed: true);
        if (denied is not null)
            return ServiceResult<ChallengeResponse>.Fail(denied.Value.Error, denied.Value.Message);

        var ids = request.CategoryIds.Distinct().ToList();
        var found = await db.Categories.CountAsync(c => ids.Contains(c.Id), ct);
        if (found != ids.Count)
            return ServiceResult<ChallengeResponse>.Fail(ServiceError.Validation, "One or more categories do not exist.");

        ReplaceCategories(challenge!, ids.Select(categoryId => (categoryId, (double?)null)));
        await db.SaveChangesAsync(ct);
        return await GetAfterChangeAsync(id, editor, ct);
    }

    // ---------- Admin moderation (UC35) ----------

    public async Task<ServiceResult<ChallengeResponse>> UnblockAsync(Viewer admin, Guid id, CancellationToken ct)
    {
        var challenge = await db.Challenges.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (challenge is null)
            return ServiceResult<ChallengeResponse>.Fail(ServiceError.NotFound, "Challenge not found.");
        if (challenge.Status != ChallengeStatus.Blocked)
            return ServiceResult<ChallengeResponse>.Fail(ServiceError.Conflict, "Only a blocked challenge can be unblocked.");

        challenge.Unblock(admin.AdminId!.Value);
        await db.NotifyPosterAsync(challenge, NotificationKind.ChallengeOpened, ct);
        await db.SaveChangesAsync(ct);
        return await GetAfterChangeAsync(id, admin, ct);
    }

    public async Task<ServiceResult<ChallengeResponse>> ManualReviewAsync(Viewer admin, Guid id, ManualReviewRequest request, CancellationToken ct)
    {
        var challenge = await db.Challenges.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (challenge is null)
            return ServiceResult<ChallengeResponse>.Fail(ServiceError.NotFound, "Challenge not found.");
        if (challenge.Status != ChallengeStatus.PendingReview)
            return ServiceResult<ChallengeResponse>.Fail(ServiceError.Conflict, "Only a challenge waiting for review can be checked by hand.");

        if (request.Approve)
            challenge.OpenByAdmin(admin.AdminId!.Value);
        else if (string.IsNullOrWhiteSpace(request.Reasons))
            return ServiceResult<ChallengeResponse>.Fail(ServiceError.Validation, "Reasons are required to block a challenge.");
        else
            challenge.BlockByAdmin(admin.AdminId!.Value, request.Reasons.Trim());
        await db.NotifyPosterAsync(challenge, request.Approve ? NotificationKind.ChallengeOpened : NotificationKind.ChallengeBlocked, ct);

        await db.SaveChangesAsync(ct);
        return await GetAfterChangeAsync(id, admin, ct);
    }

    // ---------- Checks: template rules + AI (D37) ----------

    /// <summary>
    /// Runs the template rules and the AI checks, and sets the status: rules fail → Blocked (even if the AI is down);
    /// AI unavailable → PendingReview; AI low-effort → Blocked; otherwise Open. Categories come from the classifier when it is sure.
    /// </summary>
    private async Task RunChecksAsync(Challenge challenge, IReadOnlyList<string> skills, CancellationToken ct)
    {
        var text = new ChallengeText(challenge.Id, challenge.Title, challenge.Description, challenge.Goals,
            challenge.Objectives, challenge.Deliverables, challenge.EvaluationCriteria, skills, challenge.Deadline,
            challenge.Difficulty?.ToString(), challenge.EstimatedHours, OrganizationId: challenge.PostedByOrganizationId);

        var ruleReasons = ChallengeRules.Check(new ChallengeTemplate(challenge.Title, challenge.Description, challenge.Goals,
            challenge.Objectives, challenge.Deliverables, challenge.EvaluationCriteria, skills));
        // The classifier gets the current category names, so new categories can be chosen too (D58).
        var categoryNames = await db.Categories.AsNoTracking().OrderBy(c => c.Name).Select(c => c.Name).ToListAsync(ct);
        var classification = await ai.ClassifyAsync(text with { Categories = categoryNames }, ct);
        if (classification is not null)
            await ApplyClassificationAsync(challenge, classification, ct);

        if (ruleReasons.Count > 0)
        {
            challenge.Block(0, string.Join(ReasonSeparator, ruleReasons));
            return;
        }

        // Copies are judged only against the organization's other challenges that are open now (D60); at a
        // university, only those of the same college, so colleges may post similar challenges (D65).
        var collegeId = challenge.CollegeId;
        var openIds = classification is null ? [] : await db.Challenges.AsNoTracking()
            .Where(c => c.PostedByOrganizationId == challenge.PostedByOrganizationId && c.CollegeId == collegeId
                && c.Status == ChallengeStatus.Open && c.Id != challenge.Id)
            .Select(c => c.Id)
            .ToListAsync(ct);
        var quality = classification is null ? null : await ai.CheckQualityAsync(text with { OpenChallengeIds = openIds }, ct);
        if (quality is null)
        {
            challenge.MarkPendingReview();
            return;
        }

        var score = double.IsFinite(quality.Score) ? Math.Clamp(quality.Score, 0, 1) : 0;
        var reasons = quality.Reasons is { Count: > 0 } ? string.Join(ReasonSeparator, quality.Reasons) : null;
        var adminNotes = quality.AdminNotes is { Count: > 0 } ? string.Join(ReasonSeparator, quality.AdminNotes) : null;
        if (quality.IsLowEffort)
            challenge.Block(score, reasons ?? "Low-effort challenge", adminNotes);
        else
            challenge.Open(score, reasons, adminNotes);
    }

    /// <summary>Sends the challenge's current text to the AI service after an Admin edit (D62). Best effort.</summary>
    private async Task ReindexAsync(Challenge challenge, IReadOnlyList<string> skills, CancellationToken ct)
    {
        var categoryNames = await db.Categories.AsNoTracking().OrderBy(c => c.Name).Select(c => c.Name).ToListAsync(ct);
        var text = new ChallengeText(challenge.Id, challenge.Title, challenge.Description, challenge.Goals,
            challenge.Objectives, challenge.Deliverables, challenge.EvaluationCriteria, skills, challenge.Deadline,
            challenge.Difficulty?.ToString(), challenge.EstimatedHours, categoryNames, challenge.PostedByOrganizationId);
        if (await ai.IndexAsync([text], ct) is null)
            logger.LogWarning("Could not send challenge {ChallengeId} to the AI service after an Admin edit; recommendations use the old text.",
                challenge.Id);
    }

    private async Task ApplyClassificationAsync(Challenge challenge, ClassifyResult result, CancellationToken ct)
    {
        if (result.Unclear || result.Categories is null || result.Categories.Count == 0)
            return; // the poster chooses; existing categories stay

        var scores = result.Categories
            .Where(c => !string.IsNullOrWhiteSpace(c.Name) && double.IsFinite(c.Score))
            .GroupBy(c => c.Name.Trim().ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.Max(c => c.Score));
        var names = scores.Keys.ToList();
        var known = await db.Categories.Where(c => names.Contains(c.Name.ToLower())).ToListAsync(ct);

        var unknown = names.Except(known.Select(c => c.Name.ToLowerInvariant())).ToList();
        if (unknown.Count > 0)
            logger.LogWarning("AI service returned unknown categories {Categories} for challenge {ChallengeId}; ignored.",
                string.Join(", ", unknown), challenge.Id);
        if (known.Count == 0)
            return;

        ReplaceCategories(challenge, known
            .Select(c => (c.Id, (double?)scores[c.Name.ToLowerInvariant()]))
            .OrderByDescending(x => x.Item2)
            .Take(ChallengeLimits.MaxCategories));
    }

    /// <summary>Makes the challenge's categories exactly <paramref name="wanted"/>, updating rows in place.</summary>
    private static void ReplaceCategories(Challenge challenge, IEnumerable<(int CategoryId, double? Score)> wanted)
    {
        var target = wanted.ToDictionary(w => w.CategoryId, w => w.Score);
        foreach (var existing in challenge.Categories.ToList())
        {
            if (target.Remove(existing.CategoryId, out var score))
                existing.Score = score;
            else
                challenge.Categories.Remove(existing);
        }
        foreach (var (categoryId, score) in target)
            challenge.Categories.Add(new ChallengeCategory { CategoryId = categoryId, Score = score });
    }

    // ---------- Skills (D35) ----------

    /// <summary>
    /// Links the challenge to the named skills (case-insensitive match), creating those that do not exist yet, and saves
    /// everything. New skills are added by one request at a time: when two challenges bring the same one at the same
    /// moment, the second finds the skill that the first has just added.
    /// </summary>
    private async Task SaveWithSkillsAsync(Challenge challenge, IReadOnlyList<string> names, CancellationToken ct)
    {
        var lowered = names.Select(n => n.ToLowerInvariant()).ToList();
        var existing = await db.Skills.Where(s => lowered.Contains(s.Name.ToLower())).ToListAsync(ct);
        if (names.All(n => existing.Any(s => IsSkill(s, n))))
        {
            LinkSkills(challenge, names, existing);
            await db.SaveChangesAsync(ct);
            return;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await SkillSeeder.HoldNewSkillsAsync(db, ct);
        existing = await db.Skills.Where(s => lowered.Contains(s.Name.ToLower())).ToListAsync(ct);
        LinkSkills(challenge, names, existing);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private static bool IsSkill(Skill skill, string name) => string.Equals(skill.Name, name, StringComparison.OrdinalIgnoreCase);

    private void LinkSkills(Challenge challenge, IReadOnlyList<string> names, List<Skill> existing)
    {
        var skills = names.Select(name =>
        {
            var skill = existing.FirstOrDefault(s => IsSkill(s, name));
            if (skill is null)
            {
                skill = new Skill { Name = name };
                db.Skills.Add(skill);
                existing.Add(skill);
            }
            return skill;
        }).ToList();

        var keepIds = skills.Where(s => s.Id != 0).Select(s => s.Id).ToHashSet();
        foreach (var link in challenge.RequiredSkills.Where(l => !keepIds.Contains(l.SkillId)).ToList())
            challenge.RequiredSkills.Remove(link);
        foreach (var skill in skills.Where(s => s.Id == 0 || challenge.RequiredSkills.All(l => l.SkillId != s.Id)))
            challenge.RequiredSkills.Add(new ChallengeSkill { Skill = skill });
    }

    private static ServiceResult<IReadOnlyList<string>> NormalizeSkillNames(IEnumerable<string>? names)
    {
        var result = new List<string>();
        foreach (var raw in names ?? [])
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;
            var name = SkillText.Clean(raw);
            if (name.Length > ChallengeLimits.MaxSkillLength)
                return ServiceResult<IReadOnlyList<string>>.Fail(ServiceError.Validation,
                    $"Skill names can be at most {ChallengeLimits.MaxSkillLength} characters.");
            if (!result.Contains(name, StringComparer.OrdinalIgnoreCase))
                result.Add(name);
        }
        return result;
    }

    // ---------- Template (D41) ----------

    private record TemplateLists(List<string> Objectives, List<string> Deliverables, List<string> EvaluationCriteria);

    /// <summary>Trims the list items and drops blank ones. An empty section or a too-long item is refused with 400.</summary>
    private static ServiceResult<TemplateLists> NormalizeTemplate(ChallengeRequest request)
    {
        if (request is { MinTeamSize: { } min, MaxTeamSize: { } max } && max < min)
            return ServiceResult<TemplateLists>.Fail(ServiceError.Validation, "The maximum team size cannot be below the minimum.");

        var objectives = NormalizeList(request.Objectives, "Objectives", out var error);
        var deliverables = error is null ? NormalizeList(request.Deliverables, "Deliverables", out error) : null;
        var criteria = error is null ? NormalizeList(request.EvaluationCriteria, "Evaluation criteria", out error) : null;
        return error is not null
            ? ServiceResult<TemplateLists>.Fail(ServiceError.Validation, error)
            : new TemplateLists(objectives!, deliverables!, criteria!);
    }

    private static List<string>? NormalizeList(IEnumerable<string?>? items, string section, out string? error)
    {
        var result = (items ?? []).Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => i!.Trim()).ToList();
        error = result.Count == 0 ? $"{section} must have at least one item."
            : result.Any(i => i.Length > ChallengeLimits.MaxItemLength)
                ? $"Each item in {section} can be at most {ChallengeLimits.MaxItemLength} characters."
                : null;
        return error is null ? result : null;
    }

    private static void ApplyTemplate(Challenge challenge, ChallengeRequest request, TemplateLists lists)
    {
        challenge.Title = request.Title.Trim();
        challenge.Description = request.Description.Trim();
        challenge.Goals = request.Goals.Trim();
        challenge.Objectives = lists.Objectives;
        challenge.Deliverables = lists.Deliverables;
        challenge.EvaluationCriteria = lists.EvaluationCriteria;
        challenge.Visibility = request.Visibility!.Value;
        challenge.Difficulty = request.Difficulty;
        challenge.EstimatedHours = request.EstimatedHours;
        challenge.MinTeamSize = request.MinTeamSize;
        challenge.MaxTeamSize = request.MaxTeamSize;
    }

    // ---------- Helpers ----------

    /// <summary>Company: Public, or University through a partner university. University: Public, or University for itself (partners only).</summary>
    private async Task<ServiceResult<int?>> ResolveTargetAsync(Organization poster, ChallengeRequest request, CancellationToken ct)
    {
        if (request.Visibility == ChallengeVisibility.Public)
            return request.TargetUniversityId is null
                ? ServiceResult<int?>.Ok(null)
                : ServiceResult<int?>.Fail(ServiceError.Validation, "A Public challenge has no target university.");

        if (poster.Type == OrganizationType.University)
        {
            if (request.TargetUniversityId is not null && request.TargetUniversityId != poster.Id)
                return ServiceResult<int?>.Fail(ServiceError.Validation, "A university's University challenge targets the university itself.");
            if (!poster.IsPartner)
                return ServiceResult<int?>.Fail(ServiceError.Validation, "Only partner universities can post University challenges.");
            return poster.Id;
        }

        if (request.TargetUniversityId is not { } targetId)
            return ServiceResult<int?>.Fail(ServiceError.Validation, "Choose the partner university for a University challenge.");
        var isPartner = await db.Organizations.AnyAsync(o =>
            o.Id == targetId && o.Type == OrganizationType.University && o.IsPartner, ct);
        return isPartner
            ? targetId
            : ServiceResult<int?>.Fail(ServiceError.Validation, "The target university must be a partner university.");
    }

    /// <summary>
    /// The college a university's challenge belongs to (D64). College representatives and evaluators post and edit
    /// for their own college. The lead and Admins choose any college of the university (on edit, the current one is
    /// kept unless another is given). Company challenges have no college.
    /// </summary>
    private async Task<ServiceResult<int?>> ResolveCollegeAsync(Viewer viewer, Organization organization, int? requested, int? current, CancellationToken ct)
    {
        if (organization.Type == OrganizationType.Company)
            return requested is null
                ? ServiceResult<int?>.Ok(null)
                : ServiceResult<int?>.Fail(ServiceError.Validation, "A company's challenge has no college.");

        if (!viewer.IsAdmin && !viewer.IsLead)
        {
            if (viewer.CollegeId is not { } own)
                return ServiceResult<int?>.Fail(ServiceError.Forbidden, "Only the university's colleges and its lead post its challenges.");
            return requested is null || requested == own
                ? own
                : ServiceResult<int?>.Fail(ServiceError.Validation, "You post and edit challenges for your own college only.");
        }

        if ((requested ?? current) is not { } collegeId)
            return ServiceResult<int?>.Fail(ServiceError.Validation, "Choose the college this challenge belongs to.");
        return await db.Colleges.AnyAsync(c => c.Id == collegeId && c.UniversityId == organization.Id, ct)
            ? collegeId
            : ServiceResult<int?>.Fail(ServiceError.Validation, "College not found at this university.");
    }

    /// <summary>
    /// Representatives and evaluators of the posting organization manage a challenge while it is not closed; for a
    /// university's challenge, only those of its college and the lead (D64). Admins manage every challenge (D62);
    /// with <paramref name="adminMayChangeClosed"/> also a closed or archived one.
    /// </summary>
    private static (ServiceError Error, string Message)? CheckCanManage(Viewer viewer, Challenge? challenge, bool adminMayChangeClosed = false)
    {
        if (challenge is null)
            return (ServiceError.NotFound, "Challenge not found.");
        if (viewer.IsAdmin && adminMayChangeClosed)
            return null;
        if (!viewer.IsAdmin && !viewer.ManagesChallenge(challenge.PostedByOrganizationId, challenge.CollegeId))
            return (ServiceError.Forbidden, challenge.CollegeId is null
                ? "Only the posting organization can change this challenge."
                : "Only the challenge's college and the university's lead can change this challenge.");
        if (challenge.Status is ChallengeStatus.Closed or ChallengeStatus.Archived)
            return (ServiceError.Conflict, "A closed or archived challenge cannot be changed.");
        return null;
    }

    private async Task<ServiceResult<ChallengeResponse>> GetAfterChangeAsync(Guid id, Viewer viewer, CancellationToken ct)
    {
        var response = await db.Challenges.AsNoTracking().Where(c => c.Id == id).Select(Projection).FirstAsync(ct);
        return ForViewer(response, viewer);
    }

    /// <summary>Moderation details are shown only to the posting organization and to Admins; Admin notes to Admins only (D60).</summary>
    private static ChallengeResponse ForViewer(ChallengeResponse response, Viewer viewer)
    {
        if (viewer.IsAdmin)
            return response;
        if (viewer.ManagesChallenge(response.PostedByOrganization.Id, response.College?.Id))
            return response.Moderation is null ? response : response with { Moderation = response.Moderation with { AdminNotes = null } };
        return response with { Moderation = null };
    }

    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    private static string EscapeLike(string text) =>
        text.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");

    public static readonly Expression<Func<Challenge, ChallengeResponse>> Projection = c => new ChallengeResponse(
        c.Id,
        c.Title,
        c.Description,
        c.Goals,
        c.Objectives,
        c.Deliverables,
        c.EvaluationCriteria,
        c.Difficulty,
        c.EstimatedHours,
        c.MinTeamSize,
        c.MaxTeamSize,
        c.Visibility,
        c.Status,
        c.Deadline,
        c.CreatedAt,
        new OrganizationRef(c.PostedByOrganization.Id, c.PostedByOrganization.Name),
        c.PostedByEmail,
        c.TargetUniversity == null ? null : new OrganizationRef(c.TargetUniversity.Id, c.TargetUniversity.Name),
        c.College == null ? null : new CollegeRef(c.College.Id, c.College.Name),
        c.CompletedByTeamId,
        c.Categories.OrderByDescending(x => x.Score).ThenBy(x => x.Category.Name)
            .Select(x => new CategoryRef(x.CategoryId, x.Category.Name, x.Score)).ToList(),
        c.RequiredSkills.OrderBy(x => x.Skill.Name).Select(x => x.Skill.Name).ToList(),
        new ModerationInfo(c.QualityScore, c.QualityReasons, c.QualityCheckedAt, c.ModeratedByAdminId, c.ModeratedAt, c.AdminNotes));
}
