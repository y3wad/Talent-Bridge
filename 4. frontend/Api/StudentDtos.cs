using TalentBridge.Auth;

namespace TalentBridge.Api;

/// <summary>
/// The signed-in student's own profile (backend/Students/StudentProfileDtos.cs, D102). The skills are stored names: show them
/// with <c>L.Skill(name)</c>.
/// </summary>
public sealed record StudentProfileResponse(
    string Email, string Name, OrganizationRef University, MajorRef? Major, CollegeRef? College, bool MayChooseMajor,
    IReadOnlyList<string> Skills, bool SetupCompleted)
{
    public const string Path = "api/students/me/profile";
    public const string SkillsPath = "api/students/me/skills";
    public const string SuggestionsPath = "api/students/me/skill-suggestions";
    public const string FinishPath = "api/students/me/setup/finish";
}
