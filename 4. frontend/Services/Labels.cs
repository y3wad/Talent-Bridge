using TalentBridge.Api;

namespace TalentBridge.Services;

/// <summary>What the pages call the API's values, in the language of the page: <c>L.Label(challenge.Difficulty)</c>.</summary>
public static class Labels
{
    public static string Label(this LanguageState l, ChallengeDifficulty difficulty) => difficulty switch
    {
        ChallengeDifficulty.Beginner => l.T("مبتدئ", "Beginner"),
        ChallengeDifficulty.Intermediate => l.T("متوسط", "Intermediate"),
        _ => l.T("متقدم", "Advanced"),
    };

    /// <summary>As the organization and the Admins see it.</summary>
    public static string Label(this LanguageState l, ChallengeStatus status) => status switch
    {
        ChallengeStatus.Draft => l.T("مسودة", "Draft"),
        ChallengeStatus.PendingReview => l.T("بانتظار المراجعة", "Waiting for review"),
        ChallengeStatus.Open => l.T("مفتوح", "Open"),
        ChallengeStatus.Blocked => l.T("محجوب", "Blocked"),
        ChallengeStatus.Closed => l.T("مغلق", "Closed"),
        ChallengeStatus.PendingUniversity => l.T("بانتظار الجامعة", "Waiting for the university"),
        ChallengeStatus.DeclinedByUniversity => l.T("لم توافق الجامعة", "Declined by the university"),
        ChallengeStatus.Withdrawn => l.T("مسحوب", "Withdrawn"),
        _ => l.T("مؤرشف", "Archived"),
    };

    /// <summary>The colour of the status, for the class "stage" (common.css).</summary>
    public static string Color(this ChallengeStatus status) => status switch
    {
        ChallengeStatus.PendingReview or ChallengeStatus.PendingUniversity => "orange",
        ChallengeStatus.Open => "green",
        ChallengeStatus.Blocked or ChallengeStatus.DeclinedByUniversity => "red",
        _ => "gray",
    };

    /// <summary>A company's request to a university (D135).</summary>
    public static string Label(this LanguageState l, CollaborationStatus status) => status switch
    {
        CollaborationStatus.Pending => l.T("ينتظر الرد", "Waiting for an answer"),
        CollaborationStatus.Accepted => l.T("تمت الموافقة", "Accepted"),
        CollaborationStatus.Declined => l.T("لم تتم الموافقة", "Declined"),
        CollaborationStatus.Cancelled => l.T("سحبته الشركة", "Withdrawn by the company"),
        _ => l.T("انتهى التعاون", "Collaboration ended"),
    };

    public static string Color(this CollaborationStatus status) => status switch
    {
        CollaborationStatus.Pending => "orange",
        CollaborationStatus.Accepted => "green",
        CollaborationStatus.Declined => "red",
        _ => "gray",
    };

    /// <summary>An application with a picture of the university ID.</summary>
    public static string Label(this LanguageState l, VerificationStatus status) => status switch
    {
        VerificationStatus.Pending => l.T("بانتظار المراجعة", "Waiting for review"),
        VerificationStatus.Verified => l.T("مقبول", "Approved"),
        _ => l.T("مرفوض", "Rejected"),
    };

    public static string Color(this VerificationStatus status) => status switch
    {
        VerificationStatus.Pending => "orange",
        VerificationStatus.Verified => "green",
        _ => "red",
    };

    /// <summary>A team's request to represent the university.</summary>
    public static string Label(this LanguageState l, RepresentationStatus status) => status switch
    {
        RepresentationStatus.Pending => l.T("ينتظر الرد", "Waiting for an answer"),
        RepresentationStatus.Approved => l.T("تمت الموافقة", "Approved"),
        _ => l.T("لم تتم الموافقة", "Declined"),
    };

    public static string Color(this RepresentationStatus status) => status switch
    {
        RepresentationStatus.Pending => "orange",
        RepresentationStatus.Approved => "green",
        _ => "red",
    };

    /// <summary>A student's transfer to a major of another college.</summary>
    public static string Label(this LanguageState l, MajorTransferStatus status) => status switch
    {
        MajorTransferStatus.Pending => l.T("ينتظر الرد", "Waiting for an answer"),
        MajorTransferStatus.Accepted => l.T("تم النقل", "Accepted"),
        MajorTransferStatus.Declined => l.T("رُفض النقل", "Declined"),
        _ => l.T("أُلغي الطلب", "Cancelled"),
    };

    public static string Color(this MajorTransferStatus status) => status switch
    {
        MajorTransferStatus.Pending => "orange",
        MajorTransferStatus.Accepted => "green",
        MajorTransferStatus.Declined => "red",
        _ => "gray",
    };

    public static string Label(this LanguageState l, OrganizationType type) =>
        type == OrganizationType.University ? l.T("جامعة", "University") : l.T("شركة", "Company");

    public static string Label(this LanguageState l, TeamStage stage) => stage switch
    {
        TeamStage.Forming => l.T("قيد العمل", "In progress"),
        TeamStage.Submitted => l.T("قيد التقييم", "Under review"),
        TeamStage.Finished => l.T("ظهرت النتيجة", "Result available"),
        _ => l.T("انتهى دون تسليم", "Ended without a solution"),
    };

    /// <summary>As the team sees it. A score that is already there stays hidden until the result (D48).</summary>
    public static string Label(this LanguageState l, SubmissionStatus status) => status switch
    {
        SubmissionStatus.Submitted => l.T("تم التسليم", "Submitted"),
        SubmissionStatus.UnderReview or SubmissionStatus.Evaluated => l.T("قيد التقييم", "Under review"),
        SubmissionStatus.Winner => l.T("الفريق الفائز", "Winning team"),
        SubmissionStatus.Rejected => l.T("لم يُقبل", "Not accepted"),
        _ => l.T("شارك ولم يفز", "Took part, not selected"),
    };

    /// <summary>As the organization that posted the challenge sees it.</summary>
    public static string ReviewLabel(this LanguageState l, SubmissionStatus status) => status switch
    {
        SubmissionStatus.Submitted => l.T("لم يُراجع بعد", "Not reviewed yet"),
        SubmissionStatus.UnderReview => l.T("قيد التقييم", "Under review"),
        SubmissionStatus.Evaluated => l.T("قُيّم", "Scored"),
        SubmissionStatus.Winner => l.T("الفائز", "Winner"),
        SubmissionStatus.Rejected => l.T("مرفوض", "Rejected"),
        _ => l.T("لم يُختر", "Not selected"),
    };

    /// <summary>The colour of <see cref="ReviewLabel"/>, for the class "stage" (common.css).</summary>
    public static string Color(this SubmissionStatus status) => status switch
    {
        SubmissionStatus.Submitted or SubmissionStatus.UnderReview => "orange",
        SubmissionStatus.Evaluated => "green",
        SubmissionStatus.Winner => "gold",
        SubmissionStatus.Rejected => "red",
        _ => "gray",
    };

    /// <summary>A score, or the average of several, out of 100.</summary>
    public static string Score(this LanguageState l, double score) => $"{score.ToString("0.#", l.Culture)}/100";

    public static string Label(this LanguageState l, MemberRole role) =>
        role == MemberRole.Leader ? l.T("قائد الفريق", "Team leader") : l.T("عضو", "Member");

    /// <summary>A student's answer to a job offer, as the company and the Admins see it.</summary>
    public static string Label(this LanguageState l, JobOfferStatus status) => status switch
    {
        JobOfferStatus.Pending => l.T("لم يرد بعد", "No answer yet"),
        JobOfferStatus.Accepted => l.T("قبل العرض", "Accepted"),
        JobOfferStatus.Declined => l.T("رفض العرض", "Declined"),
        _ => l.T("سُحب العرض", "Withdrawn"),
    };

    public static string Color(this JobOfferStatus status) => status switch
    {
        JobOfferStatus.Pending => "orange",
        JobOfferStatus.Accepted => "green",
        JobOfferStatus.Declined => "red",
        _ => "gray",
    };

    /// <summary>A support conversation.</summary>
    public static string Label(this LanguageState l, ThreadSummaryResponse thread) =>
        !thread.IsOpen ? l.T("مغلقة", "Closed") : thread.WaitsForAdmin ? l.T("لم تُستلم بعد", "Not taken yet") : l.T("مفتوحة", "Open");

    public static string Color(this ThreadSummaryResponse thread) => !thread.IsOpen ? "gray" : thread.WaitsForAdmin ? "orange" : "green";

    public static string Label(this LanguageState l, RewardType type) => type switch
    {
        RewardType.Cash => l.T("مبلغ مالي", "Cash"),
        RewardType.Internship => l.T("فرصة تدريب", "Internship"),
        RewardType.Certificate => l.T("شهادة", "Certificate"),
        _ => l.T("جائزة", "Prize"),
    };

    /// <summary>How many members a team may have, for example 2 to 5.</summary>
    public static string TeamSize(this LanguageState l, int? min, int? max) => (min, max) switch
    {
        ( > 1 and var least, { } most) when least == most => l.Count(most, Noun.Member),
        ( > 1 and var least, { } most) => l.T($"من {least} إلى {l.Count(most, Noun.Member)}", $"{least} to {l.Count(most, Noun.Member)}"),
        ( > 1 and var least, null) => l.T($"{l.Count(least, Noun.Member)} على الأقل", $"at least {l.Count(least, Noun.Member)}"),
        (_, 1) => l.T("مشاركة فردية", "One person"),
        (_, { } most) => l.T($"حتى {l.Count(most, Noun.Member)}", $"up to {l.Count(most, Noun.Member)}"),
        _ => l.T("أي عدد", "any size"),
    };
}
