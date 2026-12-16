namespace backend.Models;

/// <summary>
/// The team's members as they were when the submission was sent (D46). Members are fixed from submission to result,
/// so this is also the team that won or was rejected. Student profiles list challenges from these rows, so a
/// student keeps the entry whatever happens to the team afterwards. Composite key: (SubmissionId, StudentEmail).
/// </summary>
public class SubmissionMember
{
    // Used by EF Core when loading from the database.
    private SubmissionMember() { }

    internal SubmissionMember(string studentEmail, MemberRole memberRole)
    {
        StudentEmail = studentEmail;
        MemberRole = memberRole;
    }

    public int SubmissionId { get; private set; }
    public string StudentEmail { get; private set; } = string.Empty;
    public MemberRole MemberRole { get; private set; }

    public Submission Submission { get; private set; } = null!;
    public Student Student { get; private set; } = null!;
}
