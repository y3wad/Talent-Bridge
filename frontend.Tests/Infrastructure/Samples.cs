using System.Text.Json;
using TalentBridge.Api;
using TalentBridge.Auth;
using TalentBridge.Services;

namespace frontend.Tests.Infrastructure;

/// <summary>What the API answers a student, with the names and texts of people in the language of the page.</summary>
public sealed class Samples(string language)
{
    /// <summary>The time on <see cref="ClientRig"/>'s clock.</summary>
    public static readonly DateTime Now = new(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc);

    public const string Me = "s@uni.example", Friend = "friend@uni.example", Admin = "admin@site.example";
    public static readonly Guid ChallengeId = new("11111111-1111-1111-1111-111111111111");
    public static readonly Guid TeamId = new("22222222-2222-2222-2222-222222222222");
    public static readonly Guid OtherTeamId = new("33333333-3333-3333-3333-333333333333");

    public string T(string arabic, string english) => language == LanguageState.English ? english : arabic;

    public OrganizationRef Company => new(9, T("شركة المثال", "Example Company"));
    public OrganizationRef University => new(1, T("جامعة المثال", "Example University"));

    public ChallengeResponse Challenge => new(
        ChallengeId,
        T("توقع أعطال المضخات", "Predict pump failures"),
        T("وصف المشكلة", "What the problem is"),
        T("ما نريد الوصول إليه", "What we want to reach"),
        [T("الهدف الأول", "The first objective"), T("الهدف الثاني", "The second objective")],
        [T("نموذج يعمل", "A working model")],
        [T("الدقة", "Accuracy"), T("وضوح الشرح", "A clear explanation")],
        ChallengeDifficulty.Intermediate, 40, 2, 4,
        ChallengeVisibility.Public, ChallengeStatus.Open,
        Now.AddDays(10), Now.AddDays(-2),
        Company, "r@company.example", null, null, null,
        [new CategoryRef(4, "Data Science and Artificial Intelligence", 0.9)],
        ["Python"]);

    public TeamMemberResponse Leader => new(Me, T("سارة أحمد", "Sara Ahmad"), University, MemberRole.Leader, Now.AddDays(-1));
    public TeamMemberResponse Colleague => new(Friend, T("ليث عمر", "Laith Omar"), University, MemberRole.Member, Now.AddHours(-5));

    /// <summary>A team of two that <see cref="Me"/> leads, and that still works on its challenge.</summary>
    public TeamResponse Team => new(
        TeamId, T("فريق النبض", "The Pulse"), new TeamChallengeRef(ChallengeId, Challenge.Title, Challenge.Deadline),
        Me, TeamStage.Forming, null, null, [Leader, Colleague], []);

    /// <summary>The same team, led by the other student.</summary>
    public TeamResponse JoinedTeam => Team with
    {
        LeaderEmail = Friend,
        Members = [Colleague with { Role = MemberRole.Leader }, Leader with { Role = MemberRole.Member }],
    };

    public InvitationResponse Invitation => new(
        5, OtherTeamId, T("فريق الأفق", "Horizon"), new TeamChallengeRef(ChallengeId, Challenge.Title, Challenge.Deadline),
        Colleague.FullName, Me, Leader.FullName, TeamInvitationStatus.Pending, Now.AddHours(-1));

    /// <summary>An invitation that the student's own team sent.</summary>
    public InvitationResponse Sent => Invitation with { Id = 6, TeamId = TeamId, TeamName = Team.Name, StudentEmail = "third@uni.example", StudentName = T("رنا سامي", "Rana Sami") };

    /// <summary>The team's solution, that waits for its review.</summary>
    public SubmissionResponse Solution => new(
        70, new ChallengeSummary(ChallengeId, Challenge.Title, Company, ChallengeStatus.Open, Challenge.Deadline),
        new TeamSummary(TeamId, Team.Name, Team.Members.Select(m => new SubmissionMemberResponse(m.Email, m.FullName, m.Role)).ToList()),
        "https://code.example/pulse", SubmissionStatus.Submitted, null, Now.AddHours(-3), []);

    public TeamResponse SubmittedTeam => Team with { Stage = TeamStage.Submitted, SubmissionId = Solution.Id };
    public TeamResponse FinishedTeam => Team with { Stage = TeamStage.Finished, SubmissionId = Solution.Id };

    /// <summary>A challenge that the automatic check could not check.</summary>
    public ChallengeResponse Waiting => Challenge with { Status = ChallengeStatus.PendingReview, Moderation = new(null, null, null, null, null, null) };

    public ChallengeResponse Blocked => Challenge with
    {
        Status = ChallengeStatus.Blocked,
        Moderation = new(0.31, "The description is vague or does not seem to match the title.; At least 2 objectives", Now.AddDays(-1), null, null,
            "Nearly identical to challenge 5f3c of another organization."),
    };

    public static PagedResponse<ChallengeResponse> Page(params ChallengeResponse[] challenges) => new(challenges, challenges.Length, 1, 20);

    public CollegeRef Engineering => new(11, T("كلية الهندسة", "Engineering"));
    public CollegeRef Science => new(12, T("كلية العلوم", "Science"));

    public OrganizationDetailResponse CompanyDetails => new(
        new OrganizationSummaryResponse(9, Company.Name, OrganizationType.Company, false, T("عمّان", "Amman"), null, 1, 0, Now.AddDays(-30)),
        [new RepresentativeResponse(21, "rep@company.example", T("سامر علي", "Samer Ali"), false, null, true)], [],
        [new EvaluatorResponse(31, "eva@company.example", T("دانا فارس", "Dana Faris"), null, true)]);

    public OrganizationDetailResponse UniversityDetails => new(
        new OrganizationSummaryResponse(1, University.Name, OrganizationType.University, true, T("إربد", "Irbid"), "uni.example", 2, 2, Now.AddDays(-60)),
        [
            new RepresentativeResponse(22, "lead@uni.example", T("نور حسن", "Nour Hasan"), true, null, true),
            new RepresentativeResponse(23, "eng@uni.example", T("رامي زيد", "Rami Zaid"), false, Engineering, false),
        ],
        [new CollegeSummaryResponse(11, Engineering.Name, 3, 1, 25), new CollegeSummaryResponse(12, Science.Name, 2, 0, 1)],
        [new EvaluatorResponse(32, "judge@uni.example", T("لينا سعد", "Lina Saad"), Engineering, true)]);

    /// <summary>A student of a university that is not a partner, with a picture of the university ID.</summary>
    public VerificationResponse Application => new(31, "huda@mail.example", T("هدى عمر سالم", "Huda Omar Salem"), VerificationMethod.StudentIdProof, VerificationStatus.Pending,
        new UniversityRef(5, T("جامعة الساحل", "Coast University"), false), null, new MajorChoice(500, T("هندسة البرمجيات", "Software Engineering"), Engineering.Name),
        new AiCheckResponse(false, 0.02, ["No camera information in the file (screenshots and messaging apps also remove it)."]), true, null, Now.AddDays(-1), null, null, null);

    public VerificationResponse Suspicious => Application with { AiCheck = new(true, 0.12, ["The applicant's name does not appear on the card."]) };

    /// <summary>The student typed a university that is not in the list, and the automatic check did not work.</summary>
    public VerificationResponse TypedUniversity => Application with { University = null, NewUniversityName = T("جامعة التلال", "Hills University"), Major = null, AiCheck = null };

    public static string Json(object answer) => JsonSerializer.Serialize(answer, ApiClient.Json);
}
