using backend.Auth;
using backend.Common;
using backend.Evaluations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

/// <summary>
/// Reviewing, scoring, rejecting and selecting the winner (flow 6, D48–D50). Evaluators of the posting organization
/// act after the deadline; the team reads its feedback after the result; Admins can delete a reward.
/// </summary>
[ApiController]
[Authorize]
public class EvaluationsController(EvaluationService evaluations, RewardService rewards, ViewerResolver viewers)
    : ViewerController(viewers)
{
    private const string Organization = Roles.Representative + "," + Roles.Evaluator + "," + Roles.Admin;

    /// <summary>Evaluator: start reviewing a submission (Submitted → UnderReview), after the deadline.</summary>
    [HttpPost("api/submissions/{id:int}/review")]
    [Authorize(Roles = Roles.Evaluator)]
    public Task<IActionResult> StartReview(int id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await evaluations.StartReviewAsync(v, id, ct), Ok), ct);

    /// <summary>Evaluator: score (0–100) with "what worked well" and "what to improve". One per evaluator.</summary>
    [HttpPost("api/submissions/{id:int}/evaluations")]
    [Authorize(Roles = Roles.Evaluator)]
    public Task<IActionResult> Evaluate(int id, EvaluateRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await evaluations.EvaluateAsync(v, id, request, ct),
            created => StatusCode(StatusCodes.Status201Created, created)), ct);

    /// <summary>Posting organization and Admins: a submission's evaluations with scores.</summary>
    [HttpGet("api/submissions/{id:int}/evaluations")]
    [Authorize(Roles = Organization)]
    public Task<IActionResult> List(int id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await evaluations.ListAsync(v, id, ct), Ok), ct);

    /// <summary>Evaluator: change your own evaluation until the submission has its result.</summary>
    [HttpPut("api/evaluations/{evaluationId:int}")]
    [Authorize(Roles = Roles.Evaluator)]
    public Task<IActionResult> Update(int evaluationId, EvaluateRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await evaluations.UpdateEvaluationAsync(v, evaluationId, request, ct), Ok), ct);

    /// <summary>Team member: your submission's feedback, after the result. No scores or evaluator names.</summary>
    [HttpGet("api/submissions/{id:int}/feedback")]
    [Authorize(Roles = Roles.Student)]
    public Task<IActionResult> Feedback(int id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await evaluations.FeedbackAsync(v, id, ct), Ok), ct);

    /// <summary>Evaluator: reject an invalid submission, with optional feedback.</summary>
    [HttpPost("api/submissions/{id:int}/reject")]
    [Authorize(Roles = Roles.Evaluator)]
    public Task<IActionResult> Reject(int id, RejectRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await evaluations.RejectAsync(v, id, request, ct), Ok), ct);

    /// <summary>Evaluator: add or change a rejected submission's feedback.</summary>
    [HttpPut("api/submissions/{id:int}/rejection-feedback")]
    [Authorize(Roles = Roles.Evaluator)]
    public Task<IActionResult> RejectionFeedback(int id, RejectionFeedbackRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await evaluations.UpdateRejectionFeedbackAsync(v, id, request, ct), Ok), ct);

    /// <summary>
    /// Evaluator: select the winner with at least one reward. Every other submission must be evaluated or rejected;
    /// evaluated ones become NotSelected and the challenge is closed.
    /// </summary>
    [HttpPost("api/submissions/{id:int}/winner")]
    [Authorize(Roles = Roles.Evaluator)]
    public Task<IActionResult> SelectWinner(int id, SelectWinnerRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await evaluations.SelectWinnerAsync(v, id, request, ct), Ok), ct);

    /// <summary>Admin override: change a reward's type, description and amount; the change is recorded (D52).</summary>
    [HttpPut("api/rewards/{rewardId:int}")]
    [Authorize(Roles = Roles.Admin)]
    public Task<IActionResult> UpdateReward(int rewardId, RewardRequest request, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await rewards.UpdateAsync(v, rewardId, request, ct), Ok), ct);

    /// <summary>
    /// Admin override: delete any reward, including a winner's last one (D52). A job offer attached to it is kept
    /// for its recipients but no longer linked to the win.
    /// </summary>
    [HttpDelete("api/rewards/{rewardId:int}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> DeleteReward(int rewardId, CancellationToken ct) =>
        this.ToActionResult(await rewards.DeleteAsync(rewardId, ct), _ => NoContent());
}
