namespace backend.Models;

/// <summary>A skill a challenge requires (part of the challenge template). Composite key: (ChallengeId, SkillId).</summary>
public class ChallengeSkill
{
    public Guid ChallengeId { get; set; }
    public int SkillId { get; set; }

    public Challenge Challenge { get; set; } = null!;
    public Skill Skill { get; set; } = null!;
}
