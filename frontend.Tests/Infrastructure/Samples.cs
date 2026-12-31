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

    /// <summary>A company's challenge for the students of <see cref="University"/>, as the company sees it: the university was asked, and has answered or not (D135).</summary>
    public ChallengeResponse Together(CollaborationStatus answer) => Challenge with
    {
        Visibility = ChallengeVisibility.University,
        TargetUniversity = University,
        Status = answer switch
        {
            CollaborationStatus.Pending => ChallengeStatus.PendingUniversity,
            CollaborationStatus.Declined => ChallengeStatus.DeclinedByUniversity,
            _ => ChallengeStatus.Open,
        },
        Collaboration = new(answer, Now.AddDays(-1), answer == CollaborationStatus.Pending ? null : Now.AddHours(-4), answer == CollaborationStatus.Declined ? T("يقع في أسابيع الامتحانات", "It falls into our exam weeks") : null),
        Moderation = new(0.82, null, Now.AddDays(-1), null, null, null),
        Revision = 3,
        HasTeams = false,
    };

    public static PagedResponse<ChallengeResponse> Page(params ChallengeResponse[] challenges) => new(challenges, challenges.Length, 1, 20);

    /// <summary>The request of <see cref="Together"/> as the university sees it, or an Admin. Only one of them can answer it.</summary>
    public CollaborationResponse Asking(CollaborationStatus answer = CollaborationStatus.Pending, bool canAnswer = true)
    {
        var (open, decided) = (answer is CollaborationStatus.Pending or CollaborationStatus.Accepted, answer is not (CollaborationStatus.Pending or CollaborationStatus.Cancelled));
        return new(ChallengeId, Challenge.Title, Company, University, answer, Now.AddDays(-1), decided ? Now.AddHours(-4) : null, decided ? "lead@uni.example" : null,
            Together(answer).Collaboration!.DeclineReason, answer is CollaborationStatus.Cancelled or CollaborationStatus.Ended ? Now.AddHours(-2) : null,
            open ? Together(answer).Status : null, open ? Challenge.Deadline : null, answer == CollaborationStatus.Pending && canAnswer);
    }

    /// <summary>Two teams of an accepted challenge; the first has submitted.</summary>
    public CollaborationProgress Progress => new(2, 1, null,
        [new(TeamId, Team.Name, Engineering, true, false, Team.Members), new(OtherTeamId, T("فريق الأفق", "Horizon"), Science, false, false, [Colleague])]);

    public static PagedResponse<CollaborationResponse> Requests(params CollaborationResponse[] requests) => new(requests, requests.Length, 1, 20);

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

    /// <summary>The majors of <see cref="Engineering"/> and <see cref="Science"/>. One is not linked to a category.</summary>
    public CollegeOption[] Colleges =>
    [
        new(11, Engineering.Name, [new(110, T("هندسة الحاسوب", "Computer Engineering"), new(3, "Computer Engineering")), new(111, T("هندسة المياه", "Water Engineering"))]),
        new(12, Science.Name, [new(120, T("الكيمياء", "Chemistry"), new(22, "Chemistry"))]),
    ];

    public static readonly NamedOption[] Categories = [new(3, "Computer Engineering"), new(9, "Civil Engineering"), new(22, "Chemistry")];

    /// <summary>The team of <see cref="Me"/> asks to represent the university.</summary>
    public RepresentationRequestResponse Request => new(TeamId, Team.Name, Team.Challenge, TeamStage.Forming,
        new RepresentationResponse(University, RepresentationStatus.Pending, Now.AddHours(-6), null), Team.Members);

    /// <summary>A student of <see cref="Engineering"/> who has done something, and one without a major.</summary>
    public UniversityStudentResponse Student => new(Me, Leader.FullName, new(110, Colleges[0].Majors[0].Name), Engineering, true, 2, 1, 1, 0);
    public UniversityStudentResponse NewStudent => new("new@uni.example", T("رنا سامي", "Rana Sami"), null, null, true, 0, 0, 0, 0);

    /// <summary><see cref="Engineering"/> asks <see cref="Science"/> to take a student.</summary>
    public MajorTransferResponse Transfer => new(41, new StudentRef(Me, Leader.FullName),
        new MajorInCollege(Student.Major!, Engineering), new MajorInCollege(new(120, Colleges[1].Majors[0].Name), Science),
        MajorTransferStatus.Pending, T("طلبت الطالبة النقل", "She asked for it"), "eng@uni.example", null, null, Now.AddDays(-1), null);

    /// <summary>A student of a university that is not a partner, with a picture of the university ID.</summary>
    public VerificationResponse Application => new(31, "huda@mail.example", T("هدى عمر سالم", "Huda Omar Salem"), VerificationMethod.StudentIdProof, VerificationStatus.Pending,
        new UniversityRef(5, T("جامعة الساحل", "Coast University"), false), null, new MajorChoice(500, T("هندسة البرمجيات", "Software Engineering"), Engineering.Name),
        new AiCheckResponse(false, 0.02, ["No camera information in the file (screenshots and messaging apps also remove it)."]), true, null, Now.AddDays(-1), null, null, null);

    public VerificationResponse Suspicious => Application with { AiCheck = new(true, 0.12, ["The applicant's name does not appear on the card."]) };

    /// <summary>The student typed a university that is not in the list, and the automatic check did not work.</summary>
    public VerificationResponse TypedUniversity => Application with { University = null, NewUniversityName = T("جامعة التلال", "Hills University"), Major = null, AiCheck = null };

    /// <summary>A solution that won, with a cash prize and an internship.</summary>
    public SubmissionResponse Win => Solution with
    {
        Status = SubmissionStatus.Winner,
        Rewards = [new(80, RewardType.Cash, T("للفريق كله", "For the whole team"), 500), new(81, RewardType.Internship, T("تدريب ثلاثة أشهر", "Three months"), null)],
    };

    /// <summary>A notification about the sample challenge (D104).</summary>
    public NotificationResponse Note(long id = 90, NotificationKind kind = NotificationKind.SubmissionWon, bool read = false, DateTime? at = null) =>
        new(id, kind, Challenge.Title, Team.Name, TeamId.ToString(), at ?? Now.AddHours(-2), read);

    /// <summary>An offer that came with <see cref="Win"/>: one student has accepted, the other has not answered.</summary>
    public JobOfferResponse Offer => new(51, T("مهندسة بيانات", "Data engineer"), Company, "rep@company.example", Now.AddDays(-2), new(Solution.Id, 81, ChallengeId, Challenge.Title),
        [new(Friend, Colleague.FullName, JobOfferStatus.Accepted, Now.AddDays(-1)), new(Me, Leader.FullName, JobOfferStatus.Pending, null)]);

    /// <summary>One that stands on its own, and that every student has answered.</summary>
    public JobOfferResponse OldOffer => new(50, T("محلل نظم", "Systems analyst"), Company, "eva@company.example", Now.AddDays(-9), null,
        [new("rana@uni.example", T("رنا سامي", "Rana Sami"), JobOfferStatus.Declined, Now.AddDays(-8))]);

    /// <summary><see cref="Offer"/> as <see cref="Me"/> sees it.</summary>
    public ReceivedJobOfferResponse Received => new(51, Offer.Title, Company, Offer.SentAt, Offer.Win, JobOfferStatus.Pending, null);

    /// <summary>A company's conversation that an Admin has answered.</summary>
    public ThreadSummaryResponse Talk => new(61, T("لا نستطيع إضافة مقيّم", "We cannot add an evaluator"), SupportThreadStatus.Open, Company, new(21, CompanyDetails.Representatives[0].Name, "rep@company.example"),
        null, false, new(1, T("هدى سالم", "Huda Salem")), "rep@company.example", null, Now.AddDays(-1), null, Now.AddHours(-1), 2);

    /// <summary>A conversation of <see cref="Engineering"/> about a student, that no Admin has taken.</summary>
    public ThreadSummaryResponse Report => new(62, T("بيانات غير صحيحة", "Wrong details"), SupportThreadStatus.Open, University, new(23, UniversityDetails.Representatives[1].Name, "eng@uni.example"),
        Engineering, false, null, "eng@uni.example", new(Me, Leader.FullName), Now.AddHours(-3), null, Now.AddHours(-3), 1);

    public ThreadSummaryResponse OldTalk => Talk with { Id = 60, Subject = T("سؤال عن الجوائز", "A question about rewards"), Status = SupportThreadStatus.Closed, ClosedAt = Now.AddDays(-4), LastMessageAt = Now.AddDays(-5) };

    public MessageResponse Question => new(301, 61, "rep@company.example", Talk.Representative.Name, Roles.Representative, T("يظهر خطأ عند الحفظ.", "It shows an error when we save."), Now.AddDays(-1));
    public MessageResponse Answered => new(302, 61, Admin, T("هدى سالم", "Huda Salem"), Roles.Admin, T("ما نص الخطأ؟", "What does it say?"), Now.AddHours(-1));

    public ThreadDetailResponse Conversation => new(Talk, [Question, Answered]);

    public StaffResponse[] Staff =>
    [
        new(1, Admin, T("هدى سالم", "Huda Salem"), T("مشرفة", "Moderator"), true, Now.AddDays(-90)),
        new(2, "omar@site.example", T("عمر نبيل", "Omar Nabil"), T("دعم", "Support"), true, Now.AddDays(-80)),
        new(3, "left@site.example", T("سلمى رائد", "Salma Raed"), T("دعم", "Support"), false, Now.AddDays(-70)),
    ];

    /// <summary>The student's own profile, with the setup finished.</summary>
    public static StudentProfileResponse Profile(params string[] skills) =>
        new(Me, "Sara Ahmad", new(1, "Example University"), null, null, false, skills, true);

    // the numbers of the home pages, each one different
    private static StatisticsResponse Counted => new(Now, null, null, null, null);
    public static StatisticsResponse OfStudent => Counted with { Student = new(12, 3, 2, 1, 4, 5) };
    public static StatisticsResponse OfCompany => Counted with { Representative = new(12, 3, 45, 6, new(17, 8), null) };
    public static StatisticsResponse OfUniversity => Counted with { Representative = new(12, 3, 45, 6, null, new(1200, 2, 1, 3)) };
    public static StatisticsResponse OfEvaluator => Counted with { Evaluator = new(6, 21, 2) };
    public static StatisticsResponse OfAdmin => Counted with
    {
        Admin = new(new(4, 2, 1, 5), new(1200, 14, 31, 88, 240),
            [.. Enumerable.Range(0, 12).Select(week => new WeekStatistics(new DateOnly(2026, 10, 4).AddDays(7 * week), week == 0 ? 0 : 5 * week, week % 3))]),
    };

    public static string Json(object answer) => JsonSerializer.Serialize(answer, ApiClient.Json);
}
