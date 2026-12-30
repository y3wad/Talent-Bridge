using backend.Common;
using backend.Data;
using backend.Models;
using backend.Notifications;
using backend.Submissions;
using Microsoft.EntityFrameworkCore;

namespace backend.Evaluations;

/// <summary>
/// Reviewing, scoring, rejecting and selecting the winner (flow 6, UC36–UC41). Only evaluators of the posting
/// organization do these steps (D14), and only after the deadline or once the challenge is closed (D48).
/// Valid submissions that do not win become NotSelected; Rejected marks invalid ones (D49).
/// </summary>
public class EvaluationService(AppDbContext db, SubmissionService submissions)
{
    public async Task<ServiceResult<SubmissionResponse>> StartReviewAsync(Viewer viewer, int submissionId, CancellationToken ct)
    {
        var (submission, _, error) = await LoadForEvaluatorAsync(viewer, submissionId, ct);
        if (error is not null)
            return Fail<SubmissionResponse>(error.Value);
        if (submission!.Status != SubmissionStatus.Submitted)
            return ServiceResult<SubmissionResponse>.Fail(ServiceError.Conflict, "Only a submitted submission can be put under review.");

        submission.StartReview();
        await db.SaveChangesAsync(ct);
        return (await submissions.LoadForOrganizationAsync(submissionId, ct))!;
    }

    /// <summary>Scores a submission under review. Each evaluator writes one evaluation per submission (D48).</summary>
    public async Task<ServiceResult<EvaluationResponse>> EvaluateAsync(Viewer viewer, int submissionId, EvaluateRequest request, CancellationToken ct)
    {
        var (submission, evaluatorId, error) = await LoadForEvaluatorAsync(viewer, submissionId, ct);
        if (error is not null)
            return Fail<EvaluationResponse>(error.Value);
        if (submission!.Status == SubmissionStatus.Submitted)
            return ServiceResult<EvaluationResponse>.Fail(ServiceError.Conflict, "Start the review before evaluating.");
        if (Submission.Decided.Contains(submission.Status))
            return ServiceResult<EvaluationResponse>.Fail(ServiceError.Conflict, "This submission already has its result.");
        if (await db.Evaluations.AnyAsync(e => e.SubmissionId == submissionId && e.EvaluatorId == evaluatorId, ct))
            return ServiceResult<EvaluationResponse>.Fail(ServiceError.Conflict,
                "You already evaluated this submission. Change your evaluation instead.");

        var evaluation = new Evaluation(submissionId, evaluatorId, request.Score!.Value, request.WhatWorkedWell, request.WhatToImprove);
        db.Evaluations.Add(evaluation);
        submission.MarkEvaluated();
        if (!await DbErrors.TrySaveAsync(db, ct))
            return ServiceResult<EvaluationResponse>.Fail(ServiceError.Conflict,
                "You already evaluated this submission. Change your evaluation instead.");
        return (await LoadEvaluationAsync(evaluation.Id, ct))!;
    }

    /// <summary>The author changes an evaluation until the submission has its result.</summary>
    public async Task<ServiceResult<EvaluationResponse>> UpdateEvaluationAsync(Viewer viewer, int evaluationId, EvaluateRequest request, CancellationToken ct)
    {
        var evaluation = await db.Evaluations.Include(e => e.Submission).ThenInclude(s => s.Challenge)
            .FirstOrDefaultAsync(e => e.Id == evaluationId, ct);
        if (evaluation is null)
            return ServiceResult<EvaluationResponse>.Fail(ServiceError.NotFound, "Evaluation not found.");

        var evaluatorId = await EvaluatorIdAsync(viewer, evaluation.Submission.Challenge, ct);
        if (evaluatorId is null)
            return ServiceResult<EvaluationResponse>.Fail(ServiceError.NotFound, "Evaluation not found.");
        if (evaluation.EvaluatorId != evaluatorId)
            return ServiceResult<EvaluationResponse>.Fail(ServiceError.Forbidden, "Only the evaluator who wrote it can change an evaluation.");
        if (Submission.Decided.Contains(evaluation.Submission.Status))
            return ServiceResult<EvaluationResponse>.Fail(ServiceError.Conflict, "The submission already has its result.");

        evaluation.Update(request.Score!.Value, request.WhatWorkedWell, request.WhatToImprove);
        await db.SaveChangesAsync(ct);
        return (await LoadEvaluationAsync(evaluationId, ct))!;
    }

    /// <summary>All evaluations with scores, for the posting organization's representatives and evaluators and Admins.</summary>
    public async Task<ServiceResult<IReadOnlyList<EvaluationResponse>>> ListAsync(Viewer viewer, int submissionId, CancellationToken ct)
    {
        var postedBy = await db.Submissions.Where(s => s.Id == submissionId)
            .Select(s => new { s.Challenge.PostedByOrganizationId, s.Challenge.CollegeId }).FirstOrDefaultAsync(ct);
        if (postedBy is null || !(viewer.IsAdmin || viewer.ManagesChallenge(postedBy.PostedByOrganizationId, postedBy.CollegeId)))
            return ServiceResult<IReadOnlyList<EvaluationResponse>>.Fail(ServiceError.NotFound, "Submission not found.");

        return await db.Evaluations.AsNoTracking().Where(e => e.SubmissionId == submissionId)
            .OrderBy(e => e.CreatedAt).Select(Projection).ToListAsync(ct);
    }

    /// <summary>
    /// The team's feedback on its own submission (D48): the two texts of every evaluation, only after the result,
    /// without scores or evaluator names. Students recorded in the submission only.
    /// </summary>
    public async Task<ServiceResult<TeamFeedbackResponse>> FeedbackAsync(Viewer student, int submissionId, CancellationToken ct)
    {
        var submission = await db.Submissions.AsNoTracking()
            .Where(s => s.Id == submissionId && s.Members.Any(m => m.StudentEmail == student.Email))
            .Select(s => new { s.Status, s.RejectionFeedback }).FirstOrDefaultAsync(ct);
        if (submission is null)
            return ServiceResult<TeamFeedbackResponse>.Fail(ServiceError.NotFound, "Submission not found.");

        var available = Submission.Decided.Contains(submission.Status);
        var feedback = available
            ? await db.Evaluations.AsNoTracking().Where(e => e.SubmissionId == submissionId).OrderBy(e => e.Id)
                .Select(e => new FeedbackItem(e.WhatWorkedWell, e.WhatToImprove)).ToListAsync(ct)
            : [];
        return new TeamFeedbackResponse(submissionId, submission.Status, available,
            available ? submission.RejectionFeedback : null, feedback);
    }

    /// <summary>Rejects an invalid submission before its result, with optional feedback (D19, D49).</summary>
    public async Task<ServiceResult<SubmissionResponse>> RejectAsync(Viewer viewer, int submissionId, RejectRequest request, CancellationToken ct)
    {
        var (submission, _, error) = await LoadForEvaluatorAsync(viewer, submissionId, ct);
        if (error is not null)
            return Fail<SubmissionResponse>(error.Value);
        if (Submission.Decided.Contains(submission!.Status))
            return ServiceResult<SubmissionResponse>.Fail(ServiceError.Conflict, "This submission already has its result.");

        submission.Reject(request.Feedback);
        await NotifyResultsAsync(submission.Challenge, [submission], ct);
        await db.SaveChangesAsync(ct);
        return (await submissions.LoadForOrganizationAsync(submissionId, ct))!;
    }

    /// <summary>Adds or changes the feedback of a rejected submission afterwards (D19).</summary>
    public async Task<ServiceResult<SubmissionResponse>> UpdateRejectionFeedbackAsync(
        Viewer viewer, int submissionId, RejectionFeedbackRequest request, CancellationToken ct)
    {
        var (submission, _, error) = await LoadForEvaluatorAsync(viewer, submissionId, ct, checkReviewWindow: false);
        if (error is not null)
            return Fail<SubmissionResponse>(error.Value);
        if (submission!.Status != SubmissionStatus.Rejected)
            return ServiceResult<SubmissionResponse>.Fail(ServiceError.Conflict, "Only a rejected submission has rejection feedback.");

        submission.UpdateRejectionFeedback(string.IsNullOrWhiteSpace(request.Feedback) ? null : request.Feedback.Trim());
        await db.SaveChangesAsync(ct);
        return (await submissions.LoadForOrganizationAsync(submissionId, ct))!;
    }

    /// <summary>
    /// Selects the winner (flow 6, D20, D49) in one transaction: the submission becomes Winner, the challenge is
    /// completed by its team and closed, the rewards are granted, and every other evaluated submission becomes
    /// NotSelected. Every other submission must be evaluated or rejected first, so each team gets its feedback.
    /// </summary>
    public async Task<ServiceResult<WinnerResponse>> SelectWinnerAsync(Viewer viewer, int submissionId, SelectWinnerRequest request, CancellationToken ct)
    {
        if (request.Rewards.Count == 0)
            return ServiceResult<WinnerResponse>.Fail(ServiceError.Validation, "Selecting a winner needs at least one reward.");
        for (var i = 0; i < request.Rewards.Count; i++)
        {
            var reward = request.Rewards[i];
            if (string.IsNullOrWhiteSpace(reward.Description))
                return ServiceResult<WinnerResponse>.Fail(ServiceError.Validation, $"Reward {i + 1}: a description is required.");
            if (Reward.AmountError(reward.Type!.Value, reward.Amount) is { } amountError)
                return ServiceResult<WinnerResponse>.Fail(ServiceError.Validation, $"Reward {i + 1}: {amountError}");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Lock the challenge row so two evaluators cannot select winners at the same time.
        var challengeId = await db.Submissions.Where(s => s.Id == submissionId).Select(s => (Guid?)s.ChallengeId).FirstOrDefaultAsync(ct);
        if (challengeId is null)
            return ServiceResult<WinnerResponse>.Fail(ServiceError.NotFound, "Submission not found.");
        await db.Challenges.FromSqlInterpolated($"SELECT * FROM \"Challenges\" WHERE \"Id\" = {challengeId} FOR UPDATE").ToListAsync(ct);

        var (submission, evaluatorId, error) = await LoadForEvaluatorAsync(viewer, submissionId, ct);
        if (error is not null)
            return Fail<WinnerResponse>(error.Value);
        var challenge = submission!.Challenge;
        if (challenge.CompletedByTeamId is not null)
            return ServiceResult<WinnerResponse>.Fail(ServiceError.Conflict, "This challenge already has a winner.");
        if (submission.Status != SubmissionStatus.Evaluated)
            return ServiceResult<WinnerResponse>.Fail(ServiceError.Conflict, "Only an evaluated submission can be selected as the winner.");

        var others = await db.Submissions.Where(s => s.ChallengeId == challenge.Id && s.Id != submissionId).ToListAsync(ct);
        var pending = others.Where(s => s.Status is SubmissionStatus.Submitted or SubmissionStatus.UnderReview)
            .Select(s => s.Id).OrderBy(id => id).ToList();
        if (pending.Count > 0)
            return ServiceResult<WinnerResponse>.Fail(ServiceError.Conflict,
                $"Evaluate or reject every other submission first. Still waiting: {string.Join(", ", pending)}.");

        submission.MarkWinner();
        challenge.MarkCompleted(submission.TeamId);
        foreach (var reward in request.Rewards)
            db.Rewards.Add(new Reward(submissionId, evaluatorId, reward.Type!.Value, reward.Description, reward.Amount));

        var notSelected = 0;
        foreach (var other in others.Where(s => s.Status == SubmissionStatus.Evaluated))
        {
            other.MarkNotSelected();
            notSelected++;
        }
        if (challenge.Status == ChallengeStatus.Open)
            challenge.Close();
        await NotifyResultsAsync(challenge, [submission, .. others.Where(s => s.Status == SubmissionStatus.NotSelected)], ct);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var winner = (await submissions.LoadForOrganizationAsync(submissionId, ct))!;
        return new WinnerResponse(winner, notSelected, challenge.Status);
    }

    // ---------- Helpers ----------

    /// <summary>Tells everybody recorded in these submissions their result (D104).</summary>
    private async Task NotifyResultsAsync(Challenge challenge, IReadOnlyList<Submission> decided, CancellationToken ct)
    {
        var ids = decided.Select(s => s.Id).ToList();
        var members = await db.SubmissionMembers.Where(m => ids.Contains(m.SubmissionId))
            .Select(m => new { m.SubmissionId, m.StudentEmail, Team = m.Submission.Team.Name }).ToListAsync(ct);
        foreach (var submission in decided)
        {
            var own = members.Where(m => m.SubmissionId == submission.Id).ToList();
            var kind = submission.Status switch
            {
                SubmissionStatus.Winner => NotificationKind.SubmissionWon,
                SubmissionStatus.NotSelected => NotificationKind.SubmissionNotSelected,
                _ => NotificationKind.SubmissionRejected
            };
            db.Notify(own.Select(m => m.StudentEmail), kind, challenge.Title, own.FirstOrDefault()?.Team, submission.TeamId);
        }
    }

    /// <summary>
    /// Loads the submission with its challenge for an evaluator of the posting organization (403 otherwise).
    /// Unless told not to, the review must have started: the deadline passed or the challenge is closed (D48).
    /// </summary>
    private async Task<(Submission? Submission, int EvaluatorId, (ServiceError, string)? Error)> LoadForEvaluatorAsync(
        Viewer viewer, int submissionId, CancellationToken ct, bool checkReviewWindow = true)
    {
        var submission = await db.Submissions.Include(s => s.Challenge).FirstOrDefaultAsync(s => s.Id == submissionId, ct);
        if (submission is null)
            return (null, 0, (ServiceError.NotFound, "Submission not found."));

        var evaluatorId = await EvaluatorIdAsync(viewer, submission.Challenge, ct);
        if (evaluatorId is null)
            return (null, 0, (ServiceError.Forbidden, submission.Challenge.CollegeId is null
                ? "Only evaluators of the posting organization can do this."
                : "Only evaluators of the challenge's college can do this."));

        if (checkReviewWindow)
        {
            var challenge = submission.Challenge;
            var reviewOpen = challenge.Status == ChallengeStatus.Closed
                || (challenge.Status == ChallengeStatus.Open && challenge.Deadline <= DateTime.UtcNow);
            if (!reviewOpen)
                return (null, 0, (ServiceError.Conflict, challenge.Status == ChallengeStatus.Open
                    ? "Review starts after the deadline, or once the challenge is closed."
                    : "This challenge is not open for review."));
        }
        return (submission, evaluatorId.Value, null);
    }

    /// <summary>
    /// The viewer's evaluator id if they evaluate this challenge, else null: an evaluator of the posting organization,
    /// and for a university's challenge of its college (D64).
    /// </summary>
    private async Task<int?> EvaluatorIdAsync(Viewer viewer, Challenge challenge, CancellationToken ct) =>
        viewer.Role != AccountRole.Evaluator || !viewer.ManagesChallenge(challenge.PostedByOrganizationId, challenge.CollegeId)
            ? null
            : await db.Evaluators.Where(e => e.Email == viewer.Email).Select(e => (int?)e.Id).FirstOrDefaultAsync(ct);

    private static ServiceResult<T> Fail<T>((ServiceError Error, string Message) error) => ServiceResult<T>.Fail(error.Error, error.Message);

    private Task<EvaluationResponse?> LoadEvaluationAsync(int id, CancellationToken ct) =>
        db.Evaluations.AsNoTracking().Where(e => e.Id == id).Select(Projection).FirstOrDefaultAsync(ct);

    private static readonly System.Linq.Expressions.Expression<Func<Evaluation, EvaluationResponse>> Projection =
        e => new EvaluationResponse(e.Id, e.SubmissionId, new EvaluatorRef(e.Evaluator.Id, e.Evaluator.Name), e.Score,
            e.WhatWorkedWell, e.WhatToImprove, e.CreatedAt, e.UpdatedAt);
}
