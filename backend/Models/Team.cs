namespace backend.Models;

/// <summary>
/// Aggregate root for a group of students (a team of one is allowed).
/// Owns its <see cref="TeamMember"/> rows: members change only through
/// <see cref="AddMember"/> and <see cref="RemoveMember"/>.
/// Always load it with <c>.Include(t => t.Members)</c>.
/// </summary>
public class Team
{
    private readonly List<TeamMember> _members = new();

    // Used by EF Core when loading from the database.
    private Team() { }

    /// <summary>Creates a team and adds the creator as its <see cref="MemberRole.Leader"/>.</summary>
    public Team(string name, string leaderEmail, int? universityId = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Team name is required.", nameof(name));

        Id = Guid.CreateVersion7();
        Name = name.Trim();
        CreatedByEmail = EmailNormalizer.Normalize(leaderEmail);
        UniversityId = universityId;

        _members.Add(new TeamMember(Id, CreatedByEmail, MemberRole.Leader));
    }

    /// <summary>Generated in the application, never by the database.</summary>
    public Guid Id { get; private set; }

    /// <summary>The leader. Always matches the member whose role is Leader.</summary>
    public string CreatedByEmail { get; private set; } = string.Empty;

    /// <summary>Optional: the university the team represents.</summary>
    public int? UniversityId { get; set; }

    public string Name { get; set; } = string.Empty;

    public Student Creator { get; private set; } = null!;
    public Organization? University { get; private set; }
    public IReadOnlyCollection<TeamMember> Members => _members.AsReadOnly();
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

        _members.Add(new TeamMember(Id, email, MemberRole.Member));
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
}
