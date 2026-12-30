namespace backend.Models;

/// <summary>
/// A real-world problem posted by a company or university, following the challenge template.
/// Either public or directed at one partner university through <see cref="TargetUniversityId"/>.
/// Every post and edit runs the AI low-effort check; a failing challenge is blocked, never deleted.
/// </summary>
public class Challenge
{
    private string _postedByEmail = string.Empty;

    /// <summary>Generated in the application, never by the database.</summary>
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>Company or university that posted the challenge.</summary>
    public int PostedByOrganizationId { get; set; }

    /// <summary>Representative or evaluator who posted it.</summary>
    public string PostedByEmail
    {
        get => _postedByEmail;
        set => _postedByEmail = EmailNormalizer.Normalize(value);
    }

    /// <summary>Partner university for University challenges, null for Public ones.</summary>
    public int? TargetUniversityId { get; set; }

    /// <summary>Null until a winner is selected. Set only through <see cref="MarkCompleted"/>.</summary>
    public Guid? CompletedByTeamId { get; private set; }

    public string Title { get; set; } = string.Empty;

    /// <summary>The problem statement: background and the problem to solve.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>The overall aim: what the organization wants to achieve.</summary>
    public string Goals { get; set; } = string.Empty;

    /// <summary>Specific, measurable objectives (2 to 10 items).</summary>
    public List<string> Objectives { get; set; } = new();

    /// <summary>What the team must hand in, one item each.</summary>
    public List<string> Deliverables { get; set; } = new();

    /// <summary>How submissions will be judged, one criterion each.</summary>
    public List<string> EvaluationCriteria { get; set; } = new();

    /// <summary>Optional difficulty level.</summary>
    public ChallengeDifficulty? Difficulty { get; set; }

    /// <summary>Optional estimate of the work, in hours.</summary>
    public int? EstimatedHours { get; set; }

    /// <summary>Optional team size limits, checked when a team submits.</summary>
    public int? MinTeamSize { get; set; }
    public int? MaxTeamSize { get; set; }

    public ChallengeVisibility Visibility { get; set; }
    public ChallengeStatus Status { get; set; } = ChallengeStatus.Draft;

    /// <summary>Submission deadline (UTC).</summary>
    public DateTime Deadline { get; set; }

    /// <summary>Last low-effort check score from the AI service, 0 to 1.</summary>
    public double? QualityScore { get; private set; }
    public string? QualityReasons { get; private set; }

    /// <summary>Notes from the last check for Admins only, such as a near match with another organization's challenge (D60).</summary>
    public string? AdminNotes { get; private set; }
    public DateTime? QualityCheckedAt { get; private set; }

    /// <summary>Admin who last unblocked or manually checked the challenge.</summary>
    public int? ModeratedByAdminId { get; private set; }
    public DateTime? ModeratedAt { get; private set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// The college a university's challenge belongs to (D64): required for university challenges, null for company
    /// challenges. Only that college's representatives and evaluators (and the lead and Admins) manage and review it.
    /// </summary>
    public int? CollegeId { get; set; }

    public Organization PostedByOrganization { get; set; } = null!;
    public College? College { get; set; }
    public Account PostedBy { get; set; } = null!;
    public Organization? TargetUniversity { get; set; }
    public Team? CompletedByTeam { get; private set; }
    public Admin? ModeratedBy { get; private set; }
    public ICollection<ChallengeCategory> Categories { get; set; } = new List<ChallengeCategory>();
    public ICollection<ChallengeSkill> RequiredSkills { get; set; } = new List<ChallengeSkill>();
    public ICollection<Submission> Submissions { get; set; } = new List<Submission>();

    /// <summary>Teams formed for this challenge (D46).</summary>
    public ICollection<Team> Teams { get; set; } = new List<Team>();

    /// <summary>
    /// The only way to set <see cref="CompletedByTeamId"/>. Refuses to overwrite a value that is already set.
    /// </summary>
    public void MarkCompleted(Guid teamId)
    {
        if (teamId == Guid.Empty)
            throw new ArgumentException("Team id is required.", nameof(teamId));

        if (CompletedByTeamId is not null)
            throw new InvalidOperationException("This challenge has already been completed by a team.");

        CompletedByTeamId = teamId;
    }

    /// <summary>The AI check failed: hide the challenge from students and keep the result.</summary>
    public void Block(double score, string reasons, string? adminNotes = null)
    {
        EnsureEditable();
        RecordQualityCheck(score, reasons, adminNotes);
        Status = ChallengeStatus.Blocked;
    }

    /// <summary>The AI check passed: open the challenge and keep the result.</summary>
    public void Open(double score, string? reasons = null, string? adminNotes = null)
    {
        EnsureEditable();
        RecordQualityCheck(score, reasons, adminNotes);
        Status = ChallengeStatus.Open;
    }

    /// <summary>Admin override for a challenge the AI blocked by mistake.</summary>
    public void Unblock(int adminId)
    {
        if (Status != ChallengeStatus.Blocked)
            throw new InvalidOperationException("Only a blocked challenge can be unblocked.");

        RecordModeration(adminId);
        Status = ChallengeStatus.Open;
    }

    /// <summary>The AI service is unavailable: hide the challenge until an Admin checks it by hand.</summary>
    public void MarkPendingReview()
    {
        EnsureEditable();
        Status = ChallengeStatus.PendingReview;
    }

    /// <summary>Admin manual check passed (used while the AI service is unavailable).</summary>
    public void OpenByAdmin(int adminId)
    {
        EnsurePendingReview();
        RecordModeration(adminId);
        Status = ChallengeStatus.Open;
    }

    /// <summary>Admin manual check failed (used while the AI service is unavailable).</summary>
    public void BlockByAdmin(int adminId, string reasons)
    {
        if (string.IsNullOrWhiteSpace(reasons))
            throw new ArgumentException("Reasons are required to block a challenge.", nameof(reasons));

        EnsurePendingReview();
        RecordModeration(adminId);
        QualityReasons = reasons;
        Status = ChallengeStatus.Blocked;
    }

    /// <summary>
    /// An Admin edited the challenge (D62). Admins are trusted, so no checks run: a challenge that is not closed or
    /// archived opens, and a closed or archived one keeps its status. The Admin is recorded as the moderator.
    /// </summary>
    public void EditByAdmin(int adminId)
    {
        RecordModeration(adminId);
        if (Status is not (ChallengeStatus.Closed or ChallengeStatus.Archived))
            Status = ChallengeStatus.Open;
    }

    /// <summary>Closes an open challenge to new submissions. It stays visible where it was. One that is blocked or waits for a review cannot be closed (D118).</summary>
    public void Close()
    {
        if (Status != ChallengeStatus.Open)
            throw new InvalidOperationException("Only an open challenge can be closed.");
        Status = ChallengeStatus.Closed;
    }

    private void RecordQualityCheck(double score, string? reasons, string? adminNotes)
    {
        QualityScore = score;
        QualityReasons = reasons;
        AdminNotes = adminNotes;
        QualityCheckedAt = DateTime.UtcNow;
    }

    private void RecordModeration(int adminId)
    {
        ModeratedByAdminId = adminId;
        ModeratedAt = DateTime.UtcNow;
    }

    private void EnsureEditable()
    {
        if (Status is ChallengeStatus.Closed or ChallengeStatus.Archived)
            throw new InvalidOperationException("A closed or archived challenge cannot be changed.");
    }

    private void EnsurePendingReview()
    {
        if (Status != ChallengeStatus.PendingReview)
            throw new InvalidOperationException("Only a challenge waiting for review can be checked by hand.");
    }
}
