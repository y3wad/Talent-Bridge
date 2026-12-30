using TalentBridge.Api;
using TalentBridge.Auth;
using TalentBridge.Services;

namespace frontend.Tests;

public class ApiErrorTests
{
    private static readonly LanguageState Arabic = new();
    private static readonly LanguageState English = InEnglish();

    internal static LanguageState InEnglish()
    {
        var state = new LanguageState();
        state.SetLanguage(LanguageState.English);
        state.OpenPage(translated: true);
        return state;
    }

    private static ApiError Error(int status, bool fields = false) =>
        new(status, "English title", "00-t-01",
            fields ? new Dictionary<string, string[]> { ["Email"] = ["Required."] } : new Dictionary<string, string[]>(),
            null, new DateTime(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc));

    [Theory]
    [InlineData(0, "تعذّر الاتصال", "could not be reached")]
    [InlineData(400, "لم يُقبل الطلب", "not accepted")]
    [InlineData(401, "لم يتم التحقق", "could not be signed in")]
    [InlineData(403, "صلاحية", "not allowed")]
    [InlineData(404, "غير موجود", "not found")]
    [InlineData(409, "يتعارض", "conflicts")]
    [InlineData(413, "أكبر من", "larger")]
    [InlineData(429, "محاولات كثيرة", "Too many attempts")]
    [InlineData(500, "خطأ في الخادم", "on the server")]
    [InlineData(503, "خطأ في الخادم", "on the server")]
    [InlineData(418, "تعذّر إكمال", "could not be completed")]
    public void Each_status_has_its_message_in_both_languages(int status, string arabic, string english)
    {
        Assert.Contains(arabic, Error(status).Message(Arabic));
        Assert.Contains(english, Error(status).Message(English));
    }

    [Fact]
    public void A_validation_error_names_the_fields() =>
        Assert.Equal(("بعض البيانات المدخلة غير صحيحة. راجِع الحقول المحدّدة.", "Some of the information is not correct. Check the fields listed below."),
            (Error(400, fields: true).Message(Arabic), Error(400, fields: true).Message(English)));

    [Fact]
    public void A_429_without_retry_after_waits_a_minute() =>
        Assert.Equal(new DateTime(2026, 12, 26, 10, 1, 0, DateTimeKind.Utc), Error(429).RetryAt);
}

public class LoginPathsTests
{
    [Theory]
    [InlineData("challenges/12", "challenges/12")]
    [InlineData("admin?x=1", "admin?x=1")]
    [InlineData("//evil.example", null)]
    [InlineData("/\\evil.example", null)]
    [InlineData("https://evil.example", null)]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("\u0001//evil.example", null)] // browsers skip what is invisible at the start (D125)
    [InlineData("\u001f/\t/evil.example", null)]
    [InlineData("\0\\\\evil.example", null)]
    [InlineData("challenges\\..\\..\\evil.example", null)]
    [InlineData("", null)]
    public void Only_pages_of_this_site_are_returned_to(string returnUrl, string? expected) =>
        Assert.Equal(expected, LoginPaths.SafeReturn(returnUrl));

    [Fact]
    public void The_sign_in_link_brings_the_user_back() =>
        Assert.Equal("login?returnUrl=challenges%2F12&expired=1", LoginPaths.ForReturn("challenges/12", expired: true));
}

public class AccountInfoTests
{
    private static AccountInfo Account(string role, string? type = null, bool lead = false) =>
        new("a@x.example", role, "A", 1, "Org", type, lead, null, null);

    [Fact]
    public void Each_role_has_its_home_page()
    {
        Assert.Equal("dashboard", Account(Roles.Student).HomePath);
        Assert.Equal("company", Account(Roles.Representative, OrganizationTypes.Company).HomePath);
        Assert.Equal("university", Account(Roles.Representative, OrganizationTypes.University).HomePath);
        Assert.Equal("evaluator", Account(Roles.Evaluator).HomePath);
        Assert.Equal("admin", Account(Roles.Admin).HomePath);
    }

    [Fact]
    public void A_university_lead_is_named_as_such()
    {
        var (arabic, english) = (new LanguageState(), ApiErrorTests.InEnglish());
        var lead = Account(Roles.Representative, OrganizationTypes.University, lead: true);
        var college = Account(Roles.Representative, OrganizationTypes.University);

        Assert.Equal(("ممثل الجامعة الرئيسي", "ممثل كلية"), (lead.RoleLabel(arabic), college.RoleLabel(arabic)));
        Assert.Equal(("Lead university representative", "College representative"), (lead.RoleLabel(english), college.RoleLabel(english)));
    }
}
