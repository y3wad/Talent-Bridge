using TalentBridge.Data;

namespace TalentBridge.Api;

/// <summary>
/// The API's titles in the words of the English pages, where the backend writes them for programmers (D134): "submission",
/// "thread" and "two-factor" are "solution", "conversation" and "two-step verification" on the site. A title that is not
/// here is shown as the backend wrote it. The Arabic texts are in ApiTitles.cs.
/// </summary>
public static partial class ApiTitles
{
    private static readonly Dictionary<string, string> English = new()
    {
        ["Only an Admin can reset two-factor authentication for your role."] = "Only a platform admin can reset two-step verification for your account.",
        ["A reset of two-factor authentication was already asked for."] = "You have already asked to turn off two-step verification. Sign in to see when it takes effect.",
        ["You chose a new password by email a short time ago, so two-factor authentication cannot be reset by email yet."] = "You chose a new password by email a short time ago, so two-step verification cannot be turned off by email yet.",
        ["Two-factor authentication is already turned off."] = "Two-step verification is already off.",
        ["Two-factor authentication is already on."] = "Two-step verification is already on.",
        ["Too many two-factor attempts for this account."] = "Too many attempts to enter the verification code for this account.",
        ["Too many two-factor attempts from this network."] = "Too many attempts to enter the verification code from this network.",
        ["Two-factor authentication must be set up. Sign in again."] = "Two-step verification must be set up. Sign in again.",
        ["Two-factor authentication is not on for this account. Sign in again."] = "Two-step verification is no longer on for this account. Sign in again.",
        ["You cannot reset your own two-factor authentication."] = "You cannot reset two-step verification for your own account.",
        ["Two-factor authentication is not on."] = "Two-step verification is not on.",
        ["Enter your password to set up two-factor authentication."] = "Enter your password to set up two-step verification.",
        ["Two-factor authentication is required for your role and cannot be turned off."] = "Your account requires two-step verification, so it cannot be turned off.",
        ["This account has no profile."] = "This account's profile is missing. Contact the platform's team.",
        ["This account is disabled or has no profile."] = "This account is disabled, or its profile is missing.",
        ["Your major is checked against your student ID. Ask your university's lead representative or TalentBridge staff to set it."] = "Your major is set according to your university ID. Ask your university's lead representative or the platform's team to set it.",
        // Applications
        ["The ID image must be at most 5 MB. Make it smaller (crop it or lower the photo quality) and upload it again."] = "The picture of the ID must be at most 5 MB. Make it smaller (crop it or lower its quality) and upload it again.",
        ["The ID image must be a JPEG, PNG or WebP image."] = "The picture of the ID must be a JPEG, PNG or WebP file.",
        ["The ID image has too many pixels, at most 70 million in all. Take the photo in the phone's normal size and upload it again."] = "The picture of the ID has too many pixels. The limit is 70 million. Take the photo in the phone's normal size and upload it again.",
        ["This application has already been reviewed."] = "Another platform admin has already decided on this application.",
        ["Only a pending application can be reviewed."] = "Another platform admin has already decided on this application.",
        ["Rejecting an application needs a note for the applicant."] = "Write the reason for the rejection for the student.",
        ["The ID image was deleted after the retention period."] = "The picture of the ID was deleted because its storage period has ended.",
        ["The ID image is missing from file storage."] = "The picture of the ID is missing from the storage.",
        ["This application has no ID image."] = "This application has no picture of an ID.",
        ["Only TalentBridge staff review applications."] = "Only platform admins review applications.",
        ["A pending application keeps its ID image."] = "The picture of the ID is kept until there is a decision.",
        // Challenges and teams
        ["Challenge not found."] = "This challenge was not found. It may have been closed, or its deadline may have passed.",
        ["The team has no pending or approved representation."] = "The team has not requested to represent its university.",
        ["Only a pending representation request can be approved or declined."] = "This request has already been answered, or the team withdrew it.",
        ["Only a pending invitation can be cancelled."] = "This invitation has already been answered or cancelled.",
        ["Only a pending invitation can be answered or cancelled."] = "This invitation has already been answered or cancelled.",
        ["Representation request not found."] = "This request was not found. The team may have withdrawn it.",
        ["Only partner universities can post University challenges."] = "Only partner universities can post challenges for their own students.",
        ["Choose the partner university for a University challenge."] = "Choose the partner university.",
        ["Only the university's colleges and its lead post its challenges."] = "Only the university's lead representative, and the representatives and evaluators of its colleges, post its challenges.",
        ["Only the posting organization can change this challenge."] = "Only the organization that posted this challenge can edit it.",
        ["Only the challenge's college and the university's lead can change this challenge."] = "Only the challenge's college and the university's lead representative can edit this challenge.",
        ["A Public challenge has no target university."] = "A challenge for all students does not belong to one university.",
        ["A university's University challenge targets the university itself."] = "A university's own challenge is for its own students.",
        ["Only a blocked challenge can be unblocked."] = "This challenge is not blocked. Another platform admin may have decided before you.",
        ["Only a challenge waiting for review can be checked by hand."] = "This challenge is no longer waiting for review. Another platform admin may have decided before you.",
        ["This challenge has just been changed by somebody else. Open it again before you change it."] = "Somebody else has just edited this challenge. Open it again before you edit it.",
        ["This university declined the challenge. Change the challenge before you ask it again."] = "This university declined the challenge. Edit the challenge before you send it another request.",
        ["A withdrawn challenge cannot be changed."] = "This challenge was withdrawn, so it can no longer be edited.",
        ["Request not found."] = "This request was not found.",
        ["This request has already been answered or taken back."] = "This request has already been answered, or the company withdrew it.",
        ["The company has changed this challenge, and the change is being checked. You can answer when it is approved."] = "The company has edited this challenge, and the change is being reviewed. You can answer once it is approved.",
        ["The company has changed this challenge. Read it again before you answer."] = "The company has edited this challenge. Read it again before you answer.",
        ["A reason is required to decline."] = "Write why you are declining.",
        // Solutions and scores
        ["This challenge is closed to new submissions."] = "This challenge is closed and no longer accepts solutions.",
        ["This team has already submitted. Edit that submission instead."] = "This team has already submitted its solution. Replace the link instead.",
        ["This team has already submitted."] = "This team has already submitted its solution.",
        ["Submission not found."] = "This solution was not found.",
        ["A submission can be changed only before its review starts."] = "The review has started, so the solution can no longer be changed.",
        ["The challenge is closed; the submission can no longer be changed."] = "The challenge is closed, so the solution can no longer be changed.",
        ["Only the posting organization can see its submissions."] = "Only the organization that posted the challenge can see its solutions.",
        ["Only the challenge's college and the university's lead can see its submissions."] = "Only the challenge's college and the university's lead representative can see its solutions.",
        ["Only a submitted submission can be put under review."] = "Another evaluator has already started reviewing this solution.",
        ["Start the review before evaluating."] = "Start the review before you score the solution.",
        ["Only a submission under review can be evaluated."] = "Start the review before you score the solution.",
        ["This submission already has its result."] = "This solution already has its result.",
        ["The submission already has its result."] = "This solution already has its result, so its score can no longer be changed.",
        ["You already evaluated this submission. Change your evaluation instead."] = "You have already scored this solution. Edit your score instead.",
        ["Evaluation not found."] = "This score was not found.",
        ["Only the evaluator who wrote it can change an evaluation."] = "This score is from a colleague with the same name. Save your own score.",
        ["Only a rejected submission has rejection feedback."] = "This solution is not rejected.",
        ["This challenge already has a winner."] = "Another evaluator has already chosen the winner of this challenge.",
        ["Only an evaluated submission can be selected as the winner."] = "Score this solution before you choose it as the winner.",
        ["Evaluate or reject every other submission first. Still waiting: {ids}."] = "Score or reject the other solutions first.",
        ["Only evaluators of the posting organization can do this."] = "Only evaluators of the organization that posted the challenge can do this.",
        ["Only an evaluated submission can be marked as not selected."] = "Score this solution first.",
        ["A submission that already has its result cannot be rejected."] = "This solution already has its result, so it can no longer be rejected.",
        // Representatives and platform admins
        ["A university representative is either its lead or in one of its colleges."] = "A university's representative is either its lead representative or belongs to one of its colleges.",
        ["This university already has a lead. Appoint a new one to replace them."] = "This university already has a lead representative. Appoint a new one to replace them.",
        ["This email is already registered, or the university already has a lead."] = "This email is already registered, or the university already has a lead representative.",
        ["Only Admins and the university's lead representative rename representatives."] = "Only platform admins and the university's lead representative rename representatives.",
        ["Only an Admin renames the lead representative."] = "Only a platform admin renames the lead representative.",
        ["Only Admins and the university's lead representative add representatives."] = "Only platform admins and the university's lead representative add representatives.",
        ["Only Admins and the university's lead representative move representatives."] = "Only platform admins and the university's lead representative move representatives.",
        ["Only Admins and the university's lead representative disable representatives."] = "Only platform admins and the university's lead representative disable representatives.",
        ["Only Admins appoint a university's lead."] = "Only platform admins appoint a university's lead representative.",
        ["A company's representatives have no lead or college."] = "A company has no lead representative and no colleges.",
        ["The lead has no college. Appoint another lead first; this one then moves to a college."] = "The lead representative has no college. Appoint another one first; this one then moves to a college.",
        ["The lead cannot disable their own account."] = "The lead representative cannot disable their own account.",
        ["Only Admins and the organization's representatives manage evaluators."] = "Only platform admins and the organization's representatives manage evaluators.",
        ["Only Admins and the university's lead representative manage colleges."] = "Only platform admins and the university's lead representative manage colleges.",
        ["Only the college's representatives, the university's lead and Admins manage its majors."] = "Only the college's representatives, the university's lead representative and platform admins manage its majors.",
        ["The lead and Admins change a student's major directly."] = "The lead representative and platform admins change a student's major directly.",
        ["This is the only lead of a university. Appoint another lead first."] = "This is the only lead representative of a university. Appoint another one first.",
        ["This representative is already the lead."] = "This is already the lead representative.",
        ["Choose the college the current lead moves to, or remove them (not both)."] = "Choose the college the current lead representative moves to, or that they have left the university.",
        ["Another lead was appointed at the same time. Try again."] = "Another lead representative was appointed at the same time. Try again.",
        ["Admin not found."] = "This platform admin was not found.",
        ["This is the last Admin who can sign in. Add another Admin first."] = "This is the last platform admin who can sign in. Add another one first.",
        ["Only TalentBridge staff can change a reward."] = "Only platform admins can change a reward.",
        // Job offers
        ["To attach the offer to a win, give both the submission and the reward; to send it on its own, give neither."] = "To connect the offer with a win, choose both the solution and the reward. To send a separate offer, choose neither.",
        ["The reward does not belong to that submission."] = "This reward no longer belongs to this solution; it may have been removed. Choose another one, or send a separate offer.",
        ["Only the company's representatives and Admins can withdraw an offer."] = "Only the company's representatives and platform admins can withdraw an offer.",
        // Support
        ["A thread needs a subject and a first message."] = "Write the subject and the message.",
        ["Only representatives and Admins use support threads."] = "Support is only for representatives and platform admins.",
        ["Thread not found."] = "This conversation was not found, or you can no longer see it.",
        ["Representatives open threads for themselves."] = "Representatives start conversations in their own name.",
        ["Choose a college or university-wide, not both."] = "Choose a college or the whole university, not both.",
        ["A college representative opens threads for their own college or university-wide."] = "A college's representative starts conversations for their own college or for the whole university.",
        ["Only a university's threads belong to colleges."] = "Only conversations with universities belong to colleges.",
        ["Only a university's threads can report a student."] = "Only a university's conversations can report a student.",
        ["A company's threads have no college."] = "A company's conversations have no college.",
        ["This thread is closed. An Admin can reopen it."] = "The conversation was closed, so your message was not sent. The TalentBridge team can reopen it.",
        ["Only TalentBridge staff assign threads."] = "Only platform admins take or assign conversations.",
        ["No active Admin with that id."] = "This platform admin's account is disabled or no longer exists.",
        ["This thread is already university-wide."] = "This conversation already belongs to the whole university.",
        ["This thread is already in that college."] = "This conversation already belongs to that college.",
        ["Only the university's lead representative or an Admin moves a thread to a college."] = "Only the university's lead representative or a platform admin moves a conversation to a college.",
        ["This thread is already closed."] = "This conversation has already been closed.",
        ["This thread is not closed."] = "This conversation has already been reopened.",
        ["A thread about a student belongs to the student's college."] = "A conversation about a student belongs to the student's college.",
    };

    private static readonly FilledTexts EnglishTexts = new(English);

    /// <summary>The titles that have an English text of their own.</summary>
    public static IReadOnlyDictionary<string, string> OwnEnglish => English;

    /// <summary>The title in the words of the English pages, or null when the backend's own text is shown.</summary>
    public static string? InEnglish(string? title) =>
        title is null ? null : EnglishTexts.Find(title) ?? EnglishTexts.Find(WithoutWait(title));
}
