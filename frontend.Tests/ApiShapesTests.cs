using System.Reflection;
using System.Text.RegularExpressions;
using frontend.Tests.Infrastructure;
using TalentBridge.Api;
using TalentBridge.Auth;
using TalentBridge.Components.Pages.Admin;
using TalentBridge.Components.Shared;
using TalentBridge.Data;

namespace frontend.Tests;

/// <summary>
/// The site reads the API's answers into its own records (Api/*Dtos.cs). These tests compare them with the backend's
/// source, so a renamed field or a new status is noticed here and not on a page.
/// </summary>
public partial class ApiShapesTests
{
    private static readonly string Backend = Comment().Replace(string.Join('\n', Directory.EnumerateFiles(Path.Combine(RazorText.Repository, "backend"), "*.cs", SearchOption.AllDirectories)
        .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
        .Select(File.ReadAllText)), "");

    public static TheoryData<Type> Enums() => new(
        typeof(ChallengeStatus), typeof(ChallengeVisibility), typeof(ChallengeDifficulty), typeof(MemberRole), typeof(TeamStage),
        typeof(RepresentationStatus), typeof(TeamInvitationStatus), typeof(SubmissionStatus), typeof(RewardType), typeof(OrganizationType),
        typeof(VerificationMethod), typeof(VerificationStatus), typeof(MajorTransferStatus), typeof(JobOfferStatus), typeof(SupportThreadStatus), typeof(NotificationKind), typeof(PictureKind),
        typeof(CollaborationStatus));

    public static TheoryData<Type> Records() => new(
        typeof(OrganizationRef), typeof(CategoryRef), typeof(CollegeRef), typeof(ChallengeResponse), typeof(RecommendationsResponse),
        typeof(TeamChallengeRef), typeof(TeamMemberResponse), typeof(InvitationResponse), typeof(RepresentationResponse), typeof(TeamResponse),
        typeof(ChallengeSummary), typeof(SubmissionMemberResponse), typeof(TeamSummary), typeof(RewardResponse), typeof(SubmissionResponse),
        typeof(FeedbackItem), typeof(TeamFeedbackResponse), typeof(MeResponse), typeof(MajorRef), typeof(StudentMajorResponse),
        typeof(ModerationInfo), typeof(OrganizationSummaryResponse), typeof(RepresentativeResponse), typeof(EvaluatorResponse),
        typeof(CollegeSummaryResponse), typeof(OrganizationDetailResponse), typeof(AccountStatusResponse), typeof(AccountSummaryResponse), typeof(StaffResponse), typeof(AiIndexSyncReport),
        typeof(ReviewSummary), typeof(EvaluatorRef), typeof(EvaluationResponse), typeof(WinnerResponse),
        typeof(UniversityRef), typeof(AdminRef), typeof(AiCheckResponse), typeof(MajorChoice), typeof(VerificationResponse), typeof(AttemptSummary), typeof(VerificationDetailResponse),
        typeof(RepresentationRequestResponse), typeof(UniversityStudentResponse), typeof(StudentRef), typeof(MajorInCollege), typeof(MajorTransferResponse),
        typeof(JobOfferWinRef), typeof(JobOfferRecipientResponse), typeof(JobOfferResponse), typeof(ReceivedJobOfferResponse),
        typeof(RepresentativeRef), typeof(StaffRef), typeof(ReportedStudentRef), typeof(ThreadSummaryResponse), typeof(MessageResponse), typeof(ThreadDetailResponse),
        typeof(TwoFactorStatusResponse), typeof(TwoFactorSetupResponse), typeof(TwoFactorEnabledResponse), typeof(RecoveryCodesResponse),
        typeof(TwoFactorChallengeResponse), typeof(TwoFactorSelfReset), typeof(TwoFactorResetResponse),
        typeof(StatisticsResponse), typeof(StudentStatistics), typeof(RepresentativeStatistics), typeof(JobOfferStatistics), typeof(UniversityStatistics),
        typeof(EvaluatorStatistics), typeof(AdminStatistics), typeof(WaitingStatistics), typeof(TotalStatistics), typeof(WeekStatistics),
        typeof(NotificationResponse), typeof(UnreadNotificationsResponse), typeof(AccountPicturesResponse),
        typeof(CollaborationInfo), typeof(CollaborationResponse), typeof(CollaborationDetailResponse), typeof(CollaborationProgress), typeof(CollaborationTeam));

    [Theory]
    [MemberData(nameof(Enums))]
    public void The_values_are_the_backends(Type type)
    {
        var body = Regex.Match(Backend, $@"public enum {type.Name}\b\s*\{{(.*?)\}}", RegexOptions.Singleline).Groups[1].Value;

        Assert.Equal(body.Split(',').Select(v => v.Trim()).Where(v => v.Length > 0), Enum.GetNames(type));
    }

    /// <summary>What the form for a challenge asks for is what the backend asks for (D41).</summary>
    [Fact]
    public void The_limits_of_a_challenge_are_the_backends()
    {
        var limits = typeof(ChallengeTemplate).GetFields().ToDictionary(f => f.Name, f => (int)f.GetRawConstantValue()!);
        foreach (var (name, value) in limits.Where(l => l.Key is not (nameof(ChallengeTemplate.MaxTitleLength) or nameof(ChallengeTemplate.MaxDescriptionLength))))
            Assert.Contains($"public const int {name} = {value};", Backend);
        Assert.Contains($"[Required, MaxLength({limits[nameof(ChallengeTemplate.MaxTitleLength)]})] string Title,", Backend);
        Assert.Contains($"[Required, MaxLength({limits[nameof(ChallengeTemplate.MaxDescriptionLength)]})] string Description,", Backend);
    }

    [Fact]
    public void The_longest_name_of_a_field_is_the_backends() =>
        Assert.Contains($"public record CategoryRequest([Required, MaxLength({AdminFields.MaxNameLength})] string Name);", Backend);

    [Fact]
    public void The_limits_of_a_job_offer_are_the_backends()
    {
        Assert.Contains($"public const int MaxTitleLength = {JobOfferResponse.MaxTitleLength};", Backend);
        Assert.Contains($"public const int MaxRecipients = {JobOfferResponse.MaxRecipients};", Backend);
    }

    [Fact]
    public void The_limits_of_a_support_conversation_are_the_backends()
    {
        Assert.Contains($"public const int MaxSubjectLength = {ThreadSummaryResponse.MaxSubjectLength};", Backend);
        Assert.Contains($"public const int MaxBodyLength = {MessageResponse.MaxBodyLength};", Backend);
    }

    [Fact]
    public void The_longest_note_to_an_applicant_is_the_backends() =>
        Assert.Contains($"public const int MaxReviewNoteLength = {VerificationResponse.MaxNoteLength};", Backend);

    [Fact]
    public void The_longest_reason_for_declining_a_challenge_is_the_backends() =>
        Assert.Contains($"public const int MaxReasonLength = {CollaborationResponse.MaxReasonLength};", Backend);

    [Fact]
    public void Notifications_are_kept_as_long_as_the_page_says() =>
        Assert.Contains($"public int KeepDays {{ get; set; }} = {NotificationResponse.KeepDays};", Backend);

    /// <summary>Of a university's colleges, majors, students and transfers (D117).</summary>
    [Fact]
    public void The_limits_of_a_university_are_the_backends()
    {
        foreach (var file in new[] { "College.cs", "Major.cs" })
            Assert.Contains($"public const int MaxNameLength = {MajorForm.MaxNameLength};", Model(file));
        Assert.Contains($"public const int MaxNoteLength = {MajorTransferResponse.MaxNoteLength};", Model("MajorTransfer.cs"));
        Assert.Contains($"public const int MaxStudents = {UniversityStudentResponse.MostAtOnce};", Backend);

        static string Model(string file) => File.ReadAllText(Path.Combine(RazorText.Repository, "backend", "Models", file));
    }

    [Theory]
    [MemberData(nameof(Records))]
    public void Every_field_is_in_the_backends_answer(Type type)
    {
        var fields = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance).MaxBy(c => c.GetParameters().Length)!
            .GetParameters().Select(p => p.Name!).ToList();

        // Two parts of the backend may each have a record with this name, such as CategoryRef: one of them must have every field.
        var missing = Regex.Matches(Backend, $@"record {type.Name}\(")
            .Select(start => fields.Except(FieldsFrom(start.Index + start.Length)).ToList()).MinBy(m => m.Count);

        Assert.True(missing is not null, $"The backend has no record {type.Name}.");
        Assert.True(missing.Count == 0, $"{type.Name}: not in the backend: {string.Join(", ", missing)}");
    }

    /// <summary>The names of a record's fields, from the position after its opening bracket, and of the properties in its body such as a photo (D124).</summary>
    private static List<string> FieldsFrom(int position)
    {
        var (open, field, fields) = (0, position, new List<string>());
        for (; ; position++)
        {
            var c = Backend[position];
            if (c == ',' && open == 0 || c == ')' && open == 0)
            {
                fields.Add(Name().Match(Backend[field..position]).Groups[1].Value);
                field = position + 1;
                if (c == ')')
                    return [.. fields, .. Properties().Match(Backend, position).Groups["name"].Captures.Select(p => p.Value)];
            }
            else if (c is '(' or '<' or '[')
                open++;
            else if (c is ')' or '>' or ']')
                open--;
        }
    }

    [GeneratedRegex(@"///[^\n]*")]
    private static partial Regex Comment();

    // the last word, without a default value
    [GeneratedRegex(@"(\w+)\s*(?:=[^=]*)?$")]
    private static partial Regex Name();

    [GeneratedRegex(@"\G\)[^;{]*\{(?:[^{}]*?public [\w<>?]+ (?<name>\w+) \{ get;[^}]*\})*")]
    private static partial Regex Properties();
}
