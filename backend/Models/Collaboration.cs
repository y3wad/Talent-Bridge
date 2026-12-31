namespace backend.Models;

/// <summary>
/// A company's request to a partner university to run a challenge together, and what became of it (D135). Students see the
/// challenge only once the university has accepted. A challenge keeps all its requests; at most one of them is pending or
/// accepted. Changes only through <see cref="Challenge"/>, which keeps its own status in step.
/// </summary>
public class Collaboration
{
    private string? _decidedByEmail;

    /// <summary>Longest reason for declining, in characters.</summary>
    public const int MaxReasonLength = 1000;

    public int Id { get; private set; }

    public Guid ChallengeId { get; private set; }

    /// <summary>The partner university that was asked.</summary>
    public int UniversityId { get; private set; }

    public CollaborationStatus Status { get; private set; } = CollaborationStatus.Pending;

    /// <summary>
    /// The challenge's title as the university last got it. It is all that the university keeps of the challenge after it
    /// declined, or after the company took the request back.
    /// </summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>The <see cref="Challenge.Revision"/> that the university last got: the one it answered, or a later one after accepting.</summary>
    public int Revision { get; private set; }

    public DateTime RequestedAt { get; private set; }

    /// <summary>The lead representative, or the Admin when the university had no active one.</summary>
    public string? DecidedByEmail
    {
        get => _decidedByEmail;
        private set => _decidedByEmail = value is null ? null : EmailNormalizer.Normalize(value);
    }

    public DateTime? DecidedAt { get; private set; }

    /// <summary>Why the university declined. The company reads it.</summary>
    public string? DeclineReason { get; private set; }

    /// <summary>When the company took the request back (<see cref="CollaborationStatus.Cancelled"/>) or left the collaboration (<see cref="CollaborationStatus.Ended"/>).</summary>
    public DateTime? EndedAt { get; private set; }

    public Challenge Challenge { get; private set; } = null!;
    public Organization University { get; private set; } = null!;
    public Account? DecidedBy { get; private set; }

    private Collaboration() { }

    internal static Collaboration Request(Challenge challenge, int universityId) => new()
    {
        ChallengeId = challenge.Id,
        UniversityId = universityId,
        Title = challenge.Title,
        Revision = challenge.Revision,
        RequestedAt = DateTime.UtcNow
    };

    /// <summary>The company changed the challenge and the new text is approved. False when the university already has it.</summary>
    internal bool Update(Challenge challenge)
    {
        if (Revision == challenge.Revision)
            return false;
        (Title, Revision) = (challenge.Title, challenge.Revision);
        return true;
    }

    internal void Accept(string byEmail) => Decide(CollaborationStatus.Accepted, byEmail);

    internal void Decline(string byEmail, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required to decline.", nameof(reason));
        Decide(CollaborationStatus.Declined, byEmail);
        DeclineReason = reason.Trim();
    }

    /// <summary>The company goes elsewhere: a request without an answer is cancelled, an accepted one ends.</summary>
    internal void Leave()
    {
        if (Status is not (CollaborationStatus.Pending or CollaborationStatus.Accepted))
            throw new InvalidOperationException("Only a pending or accepted collaboration can be left.");
        Status = Status == CollaborationStatus.Pending ? CollaborationStatus.Cancelled : CollaborationStatus.Ended;
        EndedAt = DateTime.UtcNow;
    }

    private void Decide(CollaborationStatus decision, string byEmail)
    {
        if (Status != CollaborationStatus.Pending)
            throw new InvalidOperationException("This request has already been answered or taken back.");
        Status = decision;
        DecidedByEmail = byEmail;
        DecidedAt = DateTime.UtcNow;
    }
}
