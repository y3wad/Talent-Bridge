using TalentBridge.Api;
using TalentBridge.Auth;

namespace frontend.Tests;

public class ApiErrorTests
{
    private static ApiError Error(int status, bool fields = false) =>
        new(status, "English title", "00-t-01",
            fields ? new Dictionary<string, string[]> { ["Email"] = ["Required."] } : new Dictionary<string, string[]>(),
            null, new DateTime(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc));

    [Theory]
    [InlineData(401, "لم يتم التحقق")]
    [InlineData(403, "صلاحية")]
    [InlineData(404, "غير موجود")]
    [InlineData(429, "محاولات كثيرة")]
    [InlineData(500, "خطأ في الخادم")]
    [InlineData(503, "خطأ في الخادم")]
    public void Each_status_has_its_arabic_message(int status, string expected) =>
        Assert.Contains(expected, Error(status).ArabicMessage);

    [Fact]
    public void A_validation_error_names_the_fields() =>
        Assert.Contains("الحقول", Error(400, fields: true).ArabicMessage);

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
        Assert.Equal("ممثل الجامعة الرئيسي", Account(Roles.Representative, OrganizationTypes.University, lead: true).RoleLabel);
        Assert.Equal("ممثل كلية", Account(Roles.Representative, OrganizationTypes.University).RoleLabel);
    }
}
