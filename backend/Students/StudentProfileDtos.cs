using System.ComponentModel.DataAnnotations;
using backend.Challenges;
using backend.Organizations;

namespace backend.Students;

public static class StudentLimits
{
    public const int MaxSkills = 20, Suggestions = 12;
}

/// <summary>
/// The signed-in student's own profile (D102). <c>MayChooseMajor</c>: the student may still pick a first major from the
/// university's list (D55, D56). <c>Skills</c>: the names, in alphabetical order; only the student sees them.
/// <c>SetupCompleted</c>: the walkthrough was finished.
/// </summary>
public record StudentProfileResponse(
    string Email, string Name, OrganizationRef University, MajorRef? Major, Support.CollegeRef? College, bool MayChooseMajor,
    IReadOnlyList<string> Skills, bool SetupCompleted);

/// <summary>The student's skills, the whole list each time: names from <c>GET /api/skills</c>. An empty list removes them all.</summary>
public record StudentSkillsRequest([Required, MaxLength(StudentLimits.MaxSkills)] List<string> Skills);
