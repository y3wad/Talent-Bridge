namespace backend.Models;

/// <summary>
/// Aggregate root for a group of students formed for one challenge (D46; a team of one is allowed).
/// A student is in at most one team per challenge. Owns its <see cref="TeamMember"/> rows and invitations:
/// members change only through the methods below. The service allows changes only while the team is
/// <see cref="TeamStage.Forming"/>. Always load it with <c>.Include(t => t.Members)</c>.
/// </summary>
public class Team
{
    private readonly List<TeamMember> _members = new();
    private readonly List<TeamInvitation> _invitations = new();

    // Used by EF Core when loading from the database.
    private Team() { }

    /// <summary>Creates a team for a challenge and adds the creator as its <see cref="MemberRole.Leader"/>.</summary>
    public Team(string name, string leaderEmail, Guid challengeId)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Team name is required.", nameof(name));

        Id = Guid.CreateVersion7();
        ChallengeId = challengeId;
        Name = name.Trim();
        CreatedByEmail = EmailNormalizer.Normalize(leaderEmail);
        CreatedAt = DateTime.UtcNow;

        _members.Add(new TeamMember(Id, ChallengeId, CreatedByEmail, MemberRole.Leader));
    }

    /// <summary>Generated in the application, never by the database.</summary>
    public Guid Id { get; private set; }

    /// <summary>The challenge the team was formed for (D46). Never changes.</summary>
    public Guid ChallengeId { get; private set; }

    /// <summary>The leader. Always matches the member whose role is Leader.</summary>
    public string CreatedByEmail { get; private set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }

    // ---------- Representing a university (D47) ----------

    /// <summary>The university the team asked to represent. Set together with <see cref="RepresentationStatus"/>.</summary>
    public int? UniversityId { get; private set; }

    /// <summary>Null when the team never asked to represent a university.</summary>
    public RepresentationStatus? RepresentationStatus { get; private set; }

    public DateTime? RepresentationRequestedAt { get; private set; }

    /// <summary>The university representative who approved or declined the request.</summary>
    public string? RepresentationDecidedByEmail { get; private set; }

    public DateTime? RepresentationDecidedAt { get; private set; }

    /// <summary>
    /// True while the request is pending or approved: then every member must come from <see cref="UniversityId"/>.
    /// </summary>
    public bool RestrictedToUniversity =>
        RepresentationStatus is Models.RepresentationStatus.Pending or Models.RepresentationStatus.Approved;

    public Challenge Challenge { get; private set; } = null!;
    public Student Creator { get; private set; } = null!;
    public Organization? University { get; private set; }
    public Account? RepresentationDecidedBy { get; private set; }
    public IReadOnlyCollection<TeamMember> Members => _members.AsReadOnly();

    /// <summary>Invitations sent by the leader (D42). Load the pending ones with the team before inviting or accepting.</summary>
    public IReadOnlyCollection<TeamInvitation> Invitations => _invitations.AsReadOnly();

    /// <summary>At most one (D43).</summary>
    public ICollection<Submission> Submissions { get; private set; } = new List<Submission>();
    public ICollection<Challenge> CompletedChallenges { get; private set; } = new List<Challenge>();

    public bool HasMember(string studentEmail)
    {
        var email = EmailNormalizer.Normalize(studentEmail);
        return _members.Any(m => m.StudentEmail == email);
    }

    /// <summary>Adds a member. Throws if the student is already in the team.</summary>
    public void AddMember(string studentEmail)
    {
        var email = EmailNormalizer.Normalize(studentEmail);

        if (_members.Any(m => m.StudentEmail == email))
            throw new InvalidOperationException($"{email} is already a member of this team.");

        _members.Add(new TeamMember(Id, ChallengeId, email, MemberRole.Member));
    }

    /// <summary>
    /// Invites a student (D42). Throws if the student is already a member or already has a pending invitation
    /// (needs the pending invitations loaded).
    /// </summary>
    public TeamInvitation Invite(string studentEmail)
    {
        var email = EmailNormalizer.Normalize(studentEmail);

        if (HasMember(email))
            throw new InvalidOperationException($"{email} is already a member of this team.");
        if (_invitations.Any(i => i.StudentEmail == email && i.Status == TeamInvitationStatus.Pending))
            throw new InvalidOperationException($"{email} already has a pending invitation to this team.");

        var invitation = new TeamInvitation(Id, email);
        _invitations.Add(invitation);
        return invitation;
    }

    /// <summary>The invited student accepts: the invitation closes and the student joins as a member.</summary>
    public void AcceptInvitation(TeamInvitation invitation)
    {
        if (invitation.TeamId != Id)
            throw new ArgumentException("The invitation belongs to another team.", nameof(invitation));

        invitation.Accept();
        AddMember(invitation.StudentEmail);
    }

    /// <summary>Cancels every pending invitation (when the team submits, D46). Needs the pending invitations loaded.</summary>
    public void CancelPendingInvitations()
    {
        foreach (var invitation in _invitations.Where(i => i.Status == TeamInvitationStatus.Pending))
            invitation.Cancel();
    }

    /// <summary>Removes a member. The leader cannot be removed.</summary>
    public void RemoveMember(string studentEmail)
    {
        var email = EmailNormalizer.Normalize(studentEmail);

        var member = _members.SingleOrDefault(m => m.StudentEmail == email)
            ?? throw new KeyNotFoundException($"{email} is not a member of this team.");

        if (member.MemberRole == MemberRole.Leader)
            throw new InvalidOperationException("The team leader cannot be removed.");

        _members.Remove(member);
    }

    /// <summary>
    /// Somebody's account is deleted (D130): when they lead the team, the member who joined first after them leads it from now
    /// on. False when nobody else is in the team.
    /// </summary>
    public bool HandOverFrom(string studentEmail)
    {
        var email = EmailNormalizer.Normalize(studentEmail);
        var next = _members.Where(m => m.StudentEmail != email).OrderBy(m => m.JoinedAt).ThenBy(m => m.StudentEmail, StringComparer.Ordinal).FirstOrDefault();
        if (next is null)
            return false;
        if (CreatedByEmail == email)
        {
            _members.Single(m => m.StudentEmail == email).MemberRole = MemberRole.Member;
            next.MemberRole = MemberRole.Leader;
            CreatedByEmail = next.StudentEmail;
        }
        return true;
    }

    /// <summary>
    /// The leader asks to represent a university (D47). The service checks that every member comes from it.
    /// Allowed when there is no request yet or the last one was declined.
    /// </summary>
    public void RequestRepresentation(int universityId)
    {
        if (RestrictedToUniversity)
            throw new InvalidOperationException("The team already asked to represent its university.");

        UniversityId = universityId;
        RepresentationStatus = Models.RepresentationStatus.Pending;
        RepresentationRequestedAt = DateTime.UtcNow;
        RepresentationDecidedByEmail = null;
        RepresentationDecidedAt = null;
    }

    /// <summary>The leader withdraws the request or gives up an approved representation.</summary>
    public void WithdrawRepresentation()
    {
        if (!RestrictedToUniversity)
            throw new InvalidOperationException("The team has no pending or approved representation.");

        UniversityId = null;
        RepresentationStatus = null;
        RepresentationRequestedAt = null;
        RepresentationDecidedByEmail = null;
        RepresentationDecidedAt = null;
    }

    /// <summary>A representative of <see cref="UniversityId"/> approves the pending request.</summary>
    public void ApproveRepresentation(string representativeEmail) =>
        DecideRepresentation(Models.RepresentationStatus.Approved, representativeEmail);

    /// <summary>A representative of <see cref="UniversityId"/> declines the pending request.</summary>
    public void DeclineRepresentation(string representativeEmail) =>
        DecideRepresentation(Models.RepresentationStatus.Declined, representativeEmail);

    private void DecideRepresentation(RepresentationStatus decision, string representativeEmail)
    {
        if (RepresentationStatus != Models.RepresentationStatus.Pending)
            throw new InvalidOperationException("Only a pending representation request can be approved or declined.");

        RepresentationStatus = decision;
        RepresentationDecidedByEmail = EmailNormalizer.Normalize(representativeEmail);
        RepresentationDecidedAt = DateTime.UtcNow;
    }
}
