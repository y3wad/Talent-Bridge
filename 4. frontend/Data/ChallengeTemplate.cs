namespace TalentBridge.Data;

/// <summary>
/// What the backend asks of a challenge (ChallengeLimits and ChallengeRules): the most it takes, and the least a challenge
/// needs so that it is not blocked. A test compares the numbers with the backend's.
/// </summary>
public static class ChallengeTemplate
{
    public const int MaxTitleLength = 200, MaxDescriptionLength = 10000, MaxGoalsLength = 3000;
    public const int MaxListItems = 10, MaxItemLength = 500;
    public const int MaxSkills = 20, MaxSkillLength = 100;
    public const int MaxEstimatedHours = 1000, MaxTeamSize = 20;
    public const int MaxCategories = 5;

    public const int MinDescriptionWords = 40, MinGoalsWords = 15;
    public const int MinObjectives = 2, MinObjectiveWords = 5, MinEvaluationCriteria = 2;

    public static int Words(string? text) => (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
}
