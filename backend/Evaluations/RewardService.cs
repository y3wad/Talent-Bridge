using backend.Common;
using backend.Data;
using backend.Models;
using backend.Submissions;
using Microsoft.EntityFrameworkCore;

namespace backend.Evaluations;

/// <summary>
/// The Admin override for rewards (D20, D52). Rewards are never deleted by cascade. TalentBridge staff can change
/// any reward (same rules as granting one, and the change is recorded) or delete any reward, including a winner's
/// last one. A job offer attached to a deleted reward is kept for its recipients but is no longer linked to the win.
/// </summary>
public class RewardService(AppDbContext db)
{
    public async Task<ServiceResult<RewardResponse>> UpdateAsync(Viewer admin, int rewardId, RewardRequest request, CancellationToken ct)
    {
        if (admin.AdminId is not int adminId)
            return ServiceResult<RewardResponse>.Fail(ServiceError.Forbidden, "Only TalentBridge staff can change a reward.");
        if (string.IsNullOrWhiteSpace(request.Description))
            return ServiceResult<RewardResponse>.Fail(ServiceError.Validation, "A reward needs a description.");
        if (Reward.AmountError(request.Type!.Value, request.Amount) is { } amountError)
            return ServiceResult<RewardResponse>.Fail(ServiceError.Validation, amountError);

        var reward = await db.Rewards.FirstOrDefaultAsync(r => r.Id == rewardId, ct);
        if (reward is null)
            return ServiceResult<RewardResponse>.Fail(ServiceError.NotFound, "Reward not found.");

        reward.UpdateByAdmin(adminId, request.Type.Value, request.Description, request.Amount);
        await db.SaveChangesAsync(ct);
        return ToResponse(reward);
    }

    public async Task<ServiceResult<bool>> DeleteAsync(int rewardId, CancellationToken ct)
    {
        var reward = await db.Rewards.Include(r => r.JobOffers).FirstOrDefaultAsync(r => r.Id == rewardId, ct);
        if (reward is null)
            return ServiceResult<bool>.Fail(ServiceError.NotFound, "Reward not found.");

        // The offer stays with its recipients; the win link is cleared as a whole (CK_JobOffers_WinLinkComplete).
        foreach (var offer in reward.JobOffers)
        {
            offer.RewardId = null;
            offer.SubmissionId = null;
        }

        db.Rewards.Remove(reward);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public static RewardResponse ToResponse(Reward r) =>
        new(r.Id, r.RewardType, r.Description, r.Amount, r.GrantedAt, r.UpdatedAt);
}
