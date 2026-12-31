using System.Text.RegularExpressions;
using TalentBridge.Api;
using TalentBridge.Auth;

namespace TalentBridge.Data;

/// <summary>
/// The text of each kind of notification, its picture, and the page it leads to (D104). {title} and {name} are what the
/// notification holds: backend/Models/Notification.cs says what they are for each kind. Teams are often called "فريق …", so the
/// Arabic texts do not put that word before the name.
/// </summary>
public static partial class NotificationTexts
{
    public sealed record Look(string Icon, string Color, string Arabic, string English);

    public static Look Of(NotificationKind kind) => kind switch
    {
        // a student
        NotificationKind.TeamInvitation => new("user-plus", "blue", "دعاك {name} إلى الانضمام إلى الفريق في تحدي {title}.", "The team {name} invites you to join it in the challenge {title}."),
        NotificationKind.InvitationAccepted => new("user-check", "green", "قبل {name} دعوتك وانضم إلى فريقك في تحدي {title}.", "{name} accepted your invitation and joined your team in the challenge {title}."),
        NotificationKind.InvitationDeclined => new("user-round-x", "orange", "اعتذر {name} عن الانضمام إلى فريقك في تحدي {title}.", "{name} declined your invitation to join your team in the challenge {title}."),
        NotificationKind.RepresentationApproved => new("landmark", "green", "وافقت {name} على أن يمثّلها فريقك في تحدي {title}.", "{name} agreed to be represented by your team in the challenge {title}."),
        NotificationKind.RepresentationDeclined => new("landmark", "red", "لم توافق {name} على أن يمثّلها فريقك في تحدي {title}.", "{name} did not agree to be represented by your team in the challenge {title}."),
        NotificationKind.SubmissionWon => new("trophy", "green", "فاز {name} في تحدي {title}. تهانينا لكم!", "Your team {name} won the challenge {title}. Congratulations!"),
        NotificationKind.SubmissionNotSelected => new("flag", "purple", "ظهرت نتيجة تحدي {title}، ولم يفز {name} هذه المرة.", "The result of the challenge {title} is out. Your team {name} did not win this time."),
        NotificationKind.SubmissionRejected => new("file-pen", "red", "لم يُقبل حل {name} في تحدي {title}. تجد السبب في صفحة الحل.", "The solution of your team {name} for the challenge {title} was not accepted. The solution's page says why."),
        NotificationKind.JobOffer => new("briefcase", "blue", "أرسلت إليك {name} عرض عمل: {title}.", "{name} sent you a job offer: {title}."),
        NotificationKind.JobOfferWithdrawn => new("briefcase", "orange", "سحبت {name} عرض العمل: {title}.", "{name} withdrew the job offer {title}."),
        NotificationKind.MajorChanged => new("graduation-cap", "green", "صار تخصصك {title} في {name}.", "Your major is now {title} at {name}."),
        NotificationKind.MajorChangeDeclined => new("graduation-cap", "red", "لم تتم الموافقة على نقلك إلى تخصص {title} في {name}.", "Your change to the major {title} at {name} was declined."),
        // who posts challenges
        NotificationKind.ChallengeOpened => new("circle-check", "green", "نُشر تحدي {title} وصار مفتوحاً للطلاب.", "The challenge {title} is published and open to students."),
        NotificationKind.ChallengeBlocked => new("ban", "red", "حُجب تحدي {title}. تجد السبب في صفحته.", "The challenge {title} was blocked. Its page says why."),
        NotificationKind.JobOfferAccepted => new("handshake", "green", "قبل {name} عرض العمل: {title}.", "{name} accepted the job offer {title}."),
        NotificationKind.JobOfferDeclined => new("briefcase", "orange", "رفض {name} عرض العمل: {title}.", "{name} declined the job offer {title}."),
        NotificationKind.SolutionsToScore => new("clipboard-check", "purple", "انتهى تسليم الحلول في تحدي {title}، وتوجد حلول تنتظر التقييم.", "The challenge {title} no longer accepts solutions, and some are waiting for a score."),
        // an Admin ended the challenge (D136)
        NotificationKind.ChallengeClosedByAdmin => new("lock", "orange", "أغلق فريق المنصة تحدي {title}، ولم يعد يستقبل حلولاً.", "The platform's team closed the challenge {title}. It no longer accepts solutions."),
        NotificationKind.ChallengeWithdrawnByAdmin => new("circle-x", "orange", "سحب فريق المنصة تحدي {title}، ولن يُفتح.", "The platform's team withdrew the challenge {title}. It will not open."),
        // a company, about its challenge with a university (D135)
        NotificationKind.ChallengeAtUniversity => new("landmark", "blue", "اجتاز تحدي {title} المراجعة، وينتظر الآن موافقة {name}.", "The challenge {title} passed the review. It now waits for {name} to accept it."),
        NotificationKind.CollaborationAccepted => new("handshake", "green", "وافقت {name} على تحدي {title}، وصار مفتوحاً لطلابها.", "{name} accepted the challenge {title}. It is now open to its students."),
        NotificationKind.CollaborationDeclined => new("landmark", "red", "لم توافق {name} على تحدي {title}. تجد السبب في صفحته.", "{name} declined the challenge {title}. Its page says why."),
        // a university
        NotificationKind.CollaborationRequested => new("handshake", "blue", "تطلب {name} التعاون مع جامعتكم في تحدي {title}.", "{name} requests a collaboration with your university on the challenge {title}."),
        NotificationKind.CollaborationChanged => new("file-pen", "orange", "عدّلت {name} تحدي {title}، وهو من تحديات جامعتكم معها.", "{name} edited the challenge {title}, which it shares with your university."),
        NotificationKind.CollaborationCancelled => new("handshake", "orange", "سُحب طلب {name} للتعاون في تحدي {title}.", "{name}'s request for a collaboration on the challenge {title} was withdrawn."),
        NotificationKind.CollaborationEnded => new("handshake", "orange", "أنهت {name} التعاون مع جامعتكم في تحدي {title}.", "{name} ended the collaboration with your university on the challenge {title}."),
        NotificationKind.CollaborationClosed => new("lock", "orange", "أُغلق تحدي {title} بالتعاون مع {name} قبل موعده النهائي، ولم يعد يستقبل حلولاً.", "The challenge {title} in collaboration with {name} was closed before its deadline. It no longer accepts solutions."),
        NotificationKind.RepresentationRequested => new("inbox", "blue", "يطلب {name} أن يمثّل الجامعة في تحدي {title}.", "The team {name} requests to represent the university in the challenge {title}."),
        NotificationKind.MajorChangeRequested => new("arrow-up-down", "blue", "يطلب {name} النقل إلى تخصص {title}.", "{name} requests a transfer to the major {title}."),
        // everybody (D124)
        NotificationKind.PhotoRemoved => new("camera", "red", "حذف فريق المنصة صورتك الشخصية. يمكنك اختيار صورة أخرى.", "The platform's team removed your photo. You can choose another one."),
        NotificationKind.BackgroundRemoved => new("image", "red", "حذف فريق المنصة خلفية ملفك. يمكنك اختيار صورة أخرى.", "The platform's team removed the background of your profile. You can choose another one."),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A kind without a text."),
    };

    /// <summary>The text in pieces. What people typed can be in either language, so each of those keeps its own direction on the page.</summary>
    public static IEnumerable<(string Text, bool Typed)> Parts(NotificationResponse notification, bool english)
    {
        var look = Of(notification.Kind);
        return Hole().Split(english ? look.English : look.Arabic).Where(part => part.Length > 0).Select(part => part switch
        {
            "{title}" => (notification.Title, true),
            "{name}" => (notification.Name ?? "", true),
            _ => (part, false),
        });
    }

    [GeneratedRegex(@"(\{title\}|\{name\})")]
    private static partial Regex Hole();

    /// <summary>The page it is about, for the account that reads it.</summary>
    public static string AddressOf(NotificationResponse notification, AccountInfo account)
    {
        var home = account.HomePath; // company, university or evaluator
        return notification.Kind switch
        {
            NotificationKind.TeamInvitation => $"challenges/{notification.TargetId}",
            NotificationKind.InvitationAccepted or NotificationKind.InvitationDeclined
                or NotificationKind.RepresentationApproved or NotificationKind.RepresentationDeclined => $"team/{notification.TargetId}",
            NotificationKind.SubmissionWon or NotificationKind.SubmissionNotSelected or NotificationKind.SubmissionRejected => $"team/{notification.TargetId}/solution",
            NotificationKind.JobOffer or NotificationKind.JobOfferWithdrawn => "offers",
            NotificationKind.MajorChanged or NotificationKind.MajorChangeDeclined => "profile",
            NotificationKind.JobOfferAccepted or NotificationKind.JobOfferDeclined => $"{home}/offers",
            NotificationKind.RepresentationRequested => "university/requests",
            NotificationKind.MajorChangeRequested => "university/transfers",
            NotificationKind.CollaborationRequested or NotificationKind.CollaborationChanged
                or NotificationKind.CollaborationCancelled or NotificationKind.CollaborationEnded or NotificationKind.CollaborationClosed => $"university/collaborations/{notification.TargetId}",
            NotificationKind.PhotoRemoved or NotificationKind.BackgroundRemoved => $"{(account.IsStudent ? "" : home + "/")}profile#pictures",
            _ => $"{home}/challenges/{notification.TargetId}",
        };
    }
}
