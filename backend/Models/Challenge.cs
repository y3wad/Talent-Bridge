namespace backend.Models;

/// <summary>
/// A real-world problem posted by a company or university, following the challenge template.
/// Either public or directed at one partner university through <see cref="TargetUniversityId"/>.
/// Every post and edit runs the AI low-effort check; a failing challenge is blocked, never deleted.
/// A company's challenge for one university opens only once that university has accepted (D135). Load it with
/// <c>.Include(c => c.Collaborations)</c> before anything that may open it.
/// </summary>
public class Challenge
{
    private string _postedByEmail = string.Empty;
    private CollaborationNews _news;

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

    /// <summary>Counts the changes of the text, starting at 1. The university answers one revision: the one it has read (D135).</summary>
    public int Revision { get; private set; } = 1;

    /// <summary>
    /// Opened for one university before universities were asked (D135). It stays open, also after changes, but it is no
    /// collaboration, because the university never accepted. Set only by the migration; over when the company goes elsewhere.
    /// </summary>
    public bool OpenedBeforeCollaborations { get; private set; }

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

    /// <summary>Every request to a university to run this challenge together, the oldest first (D135).</summary>
    public ICollection<Collaboration> Collaborations { get; private set; } = new List<Collaboration>();

    /// <summary>Closed, archived or withdrawn: it never opens again.</summary>
    public bool IsOver => Status is ChallengeStatus.Closed or ChallengeStatus.Archived or ChallengeStatus.Withdrawn;

    /// <summary>A company's challenge for one university: the university has to accept before students see it (D135).</summary>
    public bool NeedsUniversity =>
        TargetUniversityId is not null && TargetUniversityId != PostedByOrganizationId && !OpenedBeforeCollaborations;

    /// <summary>The request to the university that the challenge is for now. Null when none was sent yet, or when it was taken back.</summary>
    public Collaboration? CurrentCollaboration =>
        Collaborations.Where(c => c.UniversityId == TargetUniversityId).MaxBy(c => c.RequestedAt)
            is { Status: CollaborationStatus.Pending or CollaborationStatus.Accepted or CollaborationStatus.Declined } current ? current : null;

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

    /// <summary>The AI check passed: keep the result and open the challenge, or leave it to the university (D135).</summary>
    public void Open(double score, string? reasons = null, string? adminNotes = null)
    {
        EnsureEditable();
        RecordQualityCheck(score, reasons, adminNotes);
        Pass();
    }

    /// <summary>Admin override for a challenge the AI blocked by mistake. It does not replace the university's answer (D135).</summary>
    public void Unblock(int adminId)
    {
        if (Status != ChallengeStatus.Blocked)
            throw new InvalidOperationException("Only a blocked challenge can be unblocked.");

        RecordModeration(adminId);
        Pass();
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
        Pass();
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
    /// An Admin edited the challenge (D62). Admins are trusted, so no checks run: a challenge that is not over opens, if its
    /// university has accepted or it needs none (D135), and one that is over keeps its status. One that the university
    /// declined stays declined: only the company asks again. The Admin is recorded as the moderator.
    /// </summary>
    public void EditByAdmin(int adminId)
    {
        RecordModeration(adminId);
        if (!IsOver && Status != ChallengeStatus.DeclinedByUniversity)
            Pass();
    }

    // ---------- The university's part (D135) ----------

    /// <summary>The text was changed: the university has to read it again before it answers.</summary>
    public void MarkEdited() => Revision++;

    /// <summary>
    /// The challenge is for somebody else now. Returns the collaboration that this ends, with the university to tell, or null.
    /// The status is settled by what follows: the check, or <see cref="EditByAdmin"/>.
    /// </summary>
    public Collaboration? ChangeAudience(ChallengeVisibility visibility, int? targetUniversityId)
    {
        var left = CurrentCollaboration is { Status: CollaborationStatus.Pending or CollaborationStatus.Accepted } current ? current : null;
        left?.Leave();
        (Visibility, TargetUniversityId, OpenedBeforeCollaborations) = (visibility, targetUniversityId, false);
        if (!IsOver)
            Status = ChallengeStatus.Draft;
        return left;
    }

    /// <summary>The university accepts: the challenge opens to its students.</summary>
    public void AcceptCollaboration(string byEmail)
    {
        AnsweredRequest().Accept(byEmail);
        Status = ChallengeStatus.Open;
    }

    /// <summary>The university declines, with a reason for the company.</summary>
    public void DeclineCollaboration(string byEmail, string reason)
    {
        AnsweredRequest().Decline(byEmail, reason);
        Status = ChallengeStatus.DeclinedByUniversity;
    }

    /// <summary>The company gives the challenge up while the university has not accepted it. Returns the request that this takes back, or null after a decline.</summary>
    public Collaboration? Withdraw()
    {
        if (Status is not (ChallengeStatus.PendingUniversity or ChallengeStatus.DeclinedByUniversity))
            throw new InvalidOperationException("Only a challenge that waits for the university, or that it declined, can be withdrawn.");
        var left = CurrentCollaboration is { Status: CollaborationStatus.Pending } current ? current : null;
        left?.Leave();
        Status = ChallengeStatus.Withdrawn;
        return left;
    }

    /// <summary>What the university has to be told about the change just made. Asked once, when it is saved.</summary>
    public CollaborationNews TakeNews()
    {
        var news = _news;
        _news = CollaborationNews.None;
        return news;
    }

    /// <summary>The text is approved. It opens, unless a university has to accept it first: then that university gets the request, or the new text.</summary>
    private void Pass()
    {
        if (!NeedsUniversity)
        {
            Status = ChallengeStatus.Open;
            return;
        }

        if (CurrentCollaboration is { Status: CollaborationStatus.Pending or CollaborationStatus.Accepted } current)
        {
            if (current.Update(this))
                _news = CollaborationNews.Changed;
            Status = current.Status == CollaborationStatus.Accepted ? ChallengeStatus.Open : ChallengeStatus.PendingUniversity;
            return;
        }

        Collaborations.Add(Collaboration.Request(this, TargetUniversityId!.Value));
        _news = CollaborationNews.Requested;
        Status = ChallengeStatus.PendingUniversity;
    }

    private Collaboration AnsweredRequest() =>
        Status == ChallengeStatus.PendingUniversity && CurrentCollaboration is { } request
            ? request
            : throw new InvalidOperationException("The challenge does not wait for a university.");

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
        if (IsOver)
            throw new InvalidOperationException("A closed, archived or withdrawn challenge cannot be changed.");
    }

    private void EnsurePendingReview()
    {
        if (Status != ChallengeStatus.PendingReview)
            throw new InvalidOperationException("Only a challenge waiting for review can be checked by hand.");
    }
}

/// <summary>What a change of a challenge means for the university that it is for (D135).</summary>
public enum CollaborationNews
{
    None,
    /// <summary>It gets a request to answer.</summary>
    Requested,
    /// <summary>The challenge it was asked about, or accepted, has a new text.</summary>
    Changed
}
