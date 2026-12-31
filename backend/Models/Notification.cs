namespace backend.Models;

/// <summary>What a notification is about (D104). The website writes the text, so it follows the chosen language, also for old ones.</summary>
public enum NotificationKind
{
    /// <summary>To a student: invited to a team. Title: the challenge; name: the team; target: the challenge.</summary>
    TeamInvitation,
    /// <summary>To the team's leader. Title: the challenge; name: the student; target: the team.</summary>
    InvitationAccepted,
    InvitationDeclined,
    /// <summary>To the team's members. Title: the challenge; name: the university; target: the team.</summary>
    RepresentationApproved,
    RepresentationDeclined,
    /// <summary>To the members recorded in the submission. Title: the challenge; name: the team; target: the team.</summary>
    SubmissionWon,
    SubmissionNotSelected,
    SubmissionRejected,
    /// <summary>To a student. Title: the position; name: the company.</summary>
    JobOffer,
    JobOfferWithdrawn,
    /// <summary>To a student. Title: the major; name: its college.</summary>
    MajorChanged,
    MajorChangeDeclined,
    /// <summary>To whoever posted the challenge, after an Admin's decision. Title: the challenge; target: the challenge.</summary>
    ChallengeOpened,
    ChallengeBlocked,
    /// <summary>To whoever sent the offer. Title: the position; name: the student.</summary>
    JobOfferAccepted,
    JobOfferDeclined,
    /// <summary>To the representatives who decide. Title: the challenge; name: the team; target: the team.</summary>
    RepresentationRequested,
    /// <summary>To the representatives who decide. Title: the wanted major; name: the student.</summary>
    MajorChangeRequested,
    /// <summary>To the challenge's evaluators: it takes no more solutions, and some wait for a score. Title and target: the challenge.</summary>
    SolutionsToScore,
    /// <summary>To the owner: an Admin removed the photo or the background of the profile (D124). No title.</summary>
    PhotoRemoved,
    BackgroundRemoved,
    /// <summary>To a university's lead: a company's request, a new text of a challenge it was asked about, or the end of either (D135). Title and target: the challenge; name: the company.</summary>
    CollaborationRequested,
    CollaborationChanged,
    CollaborationCancelled,
    CollaborationEnded,
    /// <summary>To whoever posted the challenge: an Admin approved it and it now waits for the university, or the university's answer (D135). Title and target: the challenge; name: the university.</summary>
    ChallengeAtUniversity,
    CollaborationAccepted,
    CollaborationDeclined,
    /// <summary>To the representatives who manage the challenge and whoever posted it: an Admin ended it (D136). Title and target: the challenge.</summary>
    ChallengeClosedByAdmin,
    ChallengeWithdrawnByAdmin,
    /// <summary>To a university's lead: a challenge that the university had accepted was closed before its deadline (D136). Title and target: the challenge; name: the company.</summary>
    CollaborationClosed
}

/// <summary>
/// One line in an account's list of notifications (D104). It holds the names as they were, so that it stays readable, and
/// the id of the page it leads to. Written together with the action it is about; deleted after 90 days.
/// </summary>
public class Notification
{
    private string _accountEmail = string.Empty;

    public long Id { get; set; }

    public string AccountEmail
    {
        get => _accountEmail;
        set => _accountEmail = EmailNormalizer.Normalize(value);
    }

    public NotificationKind Kind { get; set; }

    /// <summary>The challenge, the position or the major; <see cref="NotificationKind"/> says which.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>The person, team, university, college or company it is about.</summary>
    public string? Name { get; set; }

    /// <summary>The id of the challenge or team whose page it leads to. Plain text, not a foreign key.</summary>
    public string? TargetId { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? ReadAt { get; set; }

    public Account Account { get; set; } = null!;
}
