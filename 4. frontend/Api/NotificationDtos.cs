namespace TalentBridge.Api;

/// <summary>What a notification is about (backend/Models/Notification.cs, D104). Data/NotificationTexts.cs has the text of each.</summary>
public enum NotificationKind
{
    TeamInvitation, InvitationAccepted, InvitationDeclined, RepresentationApproved, RepresentationDeclined,
    SubmissionWon, SubmissionNotSelected, SubmissionRejected, JobOffer, JobOfferWithdrawn, MajorChanged, MajorChangeDeclined,
    ChallengeOpened, ChallengeBlocked, JobOfferAccepted, JobOfferDeclined, RepresentationRequested, MajorChangeRequested, SolutionsToScore,
    PhotoRemoved, BackgroundRemoved,
    CollaborationRequested, CollaborationChanged, CollaborationCancelled, CollaborationEnded,
    ChallengeAtUniversity, CollaborationAccepted, CollaborationDeclined,
    ChallengeClosedByAdmin, ChallengeWithdrawnByAdmin, CollaborationClosed
}

/// <summary>
/// One of the account's own notifications (backend/Notifications/NotificationService.cs). The title is the challenge, the position
/// or the major; the name is the person, team, university, college or company; the target is the challenge or team it leads to.
/// </summary>
public sealed record NotificationResponse(long Id, NotificationKind Kind, string Title, string? Name, string? TargetId, DateTime CreatedAt, bool Read)
{
    public const string List = "api/notifications";
    /// <summary>After this many days they are deleted.</summary>
    public const int KeepDays = 90;
}

public sealed record UnreadNotificationsResponse(int Unread)
{
    public const string Path = "api/notifications/unread";
    /// <summary>Marks everything up to one notification as read.</summary>
    public const string ReadPath = "api/notifications/read";
}
