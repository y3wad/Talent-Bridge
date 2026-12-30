using TalentBridge.Api;

namespace TalentBridge.Components.Shared;

/// <summary>A reward as it is being typed (RewardFields).</summary>
public sealed class RewardDraft
{
    public RewardType Type { get; set; } = RewardType.Certificate;
    public decimal? Amount { get; set; }
    public string? Description { get; set; }

    /// <summary>Only money and prizes have an amount (Reward.AmountError in the backend).</summary>
    public bool HasAmount => Type is RewardType.Cash or RewardType.Prize;

    /// <summary>The description has only spaces, which the browser lets through.</summary>
    public bool IsIncomplete => string.IsNullOrWhiteSpace(Description);

    /// <summary>What the API gets. An amount typed before the type was changed is left out.</summary>
    public object Body => new { type = Type.ToString(), description = Description?.Trim(), amount = HasAmount ? Amount : null };
}
