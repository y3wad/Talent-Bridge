using System.Reflection;
using System.Text.Json;
using backend.Auth;
using backend.Data;
using backend.Tests.Infrastructure;
using backend.Verification;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace backend.Tests;

/// <summary>The password standard (D129): each rule, that every place where a password is chosen has it, and that old passwords still work.</summary>
public class PasswordStandardTests(ApiFactory api) : ApiTest(api)
{
    private const string TooWeak = "password1";
    private const string Good = "Zebra-Lamp-93";

    // ---------- the rules ----------

    [Theory]
    [InlineData("Zebra-Lamp-93")]
    [InlineData("Kx7mQ2vW")]
    [InlineData("Blue river 42")]
    [InlineData("Orange٣Tree7")] // another alphabet's digit is no letter; the 7 is the number
    public void Fine(string password) => Assert.Empty(PasswordStandard.Broken(password, "lina.haddad@uni.example", "Lina Haddad"));

    [Theory]
    [InlineData("Kx7mQ2v", PasswordRule.Length)]
    [InlineData("zebra-lamp-93", PasswordRule.CapitalLetter)]
    [InlineData("ZEBRA-LAMP-93", PasswordRule.SmallLetter)]
    [InlineData("Zebra-Lamp-xx", PasswordRule.Number)]
    [InlineData("Zebra-Lamp-٩٣", PasswordRule.Number)]
    [InlineData("Zebra-Lamp-ض93", PasswordRule.EnglishLetters)]
    [InlineData("Zébra-Lamp-93", PasswordRule.EnglishLetters)]
    [InlineData("Password1", PasswordRule.NotCommon)]
    [InlineData("PassWord", PasswordRule.Number, PasswordRule.NotCommon)]
    [InlineData("Password2026!", PasswordRule.NotCommon)]
    [InlineData("Qwerty#1234567890", PasswordRule.NotCommon)]
    [InlineData("P@ssw0rd!!", PasswordRule.NotCommon)]
    [InlineData("Abcd1234", PasswordRule.NotCommon)]
    [InlineData("Lina-Zebra-93", PasswordRule.NotPersonal)]
    [InlineData("xHADDADx93", PasswordRule.NotPersonal)]
    [InlineData("Lina.Haddad93", PasswordRule.NotPersonal)]
    [InlineData("", PasswordRule.Length, PasswordRule.CapitalLetter, PasswordRule.SmallLetter, PasswordRule.Number)]
    public void Broken(string password, params PasswordRule[] rules) =>
        Assert.Equal(rules, PasswordStandard.Broken(password, "lina.haddad@uni.example", "Lina Haddad"));

    [Theory]
    [InlineData("Zebra-20261234", "20261234@uni.example", null, true)]   // a number as the address
    [InlineData("Zebra-saleh-93", "ahmad.saleh99@uni.example", null, true)]
    [InlineData("Zebra-uni-93", "ahmad@uni.example", null, false)]        // the domain is not the person's
    [InlineData("Zebra-Al-93x", "x@uni.example", "Al Bo", false)]         // too short to count
    [InlineData("Quality-93xx", "x@uni.example", "Ali Omar", true)]
    [InlineData("Zebra-Lamp-93", null, null, false)]
    [InlineData("Zebra-Lamp-93", "", "  ", false)]
    [InlineData("Zebra-Lamp-93", "s@uni.example", "لينا حداد", false)]
    public void Nothing_of_the_person(string password, string? email, string? name, bool personal) =>
        Assert.Equal(personal, PasswordStandard.IsPersonal(password, email, name));

    /// <summary>A new body with a password somebody chooses must have the standard; one that only asks for the current password must not.</summary>
    [Fact]
    public void Every_body_with_a_new_password_has_the_standard()
    {
        var passwords = typeof(Program).Assembly.GetTypes()
            .Where(t => t.Name.EndsWith("Request"))
            .SelectMany(t => t.GetProperties().Where(p => p.Name.Contains("Password")).Select(p => (Type: t, Property: p)))
            .ToLookup(p => HasStandard(p.Type, p.Property), p => $"{p.Type.Name}.{p.Property.Name}");

        Assert.Equal(["ApplyRequest.Password", "ChangePasswordRequest.NewPassword", "ConfirmPasswordResetRequest.NewPassword", "CreateEvaluatorRequest.Password",
            "CreateRepresentativeRequest.Password", "CreateStaffRequest.Password", "RegisterStudentRequest.Password"], passwords[true].Order(StringComparer.Ordinal));
        Assert.Equal(["ChangePasswordRequest.CurrentPassword", "LoginRequest.Password", "TwoFactorDisableRequest.Password", "TwoFactorSetupRequest.Password"],
            passwords[false].Order(StringComparer.Ordinal));
    }

    private static bool HasStandard(Type type, PropertyInfo property) =>
        property.IsDefined(typeof(NewPasswordAttribute))
        || type.GetConstructors().SelectMany(c => c.GetParameters()).Any(p => p.Name == property.Name && p.IsDefined(typeof(NewPasswordAttribute)));

    // ---------- the places ----------

    [Fact]
    public async Task Accounts_that_an_Admin_makes()
    {
        var admin = await Admin();
        var company = await CreateCompany();
        foreach (var url in new[] { "/api/admin/staff", $"/api/organizations/{company}/representatives", $"/api/organizations/{company}/evaluators" })
        {
            object Body(string password) => new { email = Unique("person") + "@acme.test", password, name = "Rania Khoury", jobTitle = "Support" };

            Refused(await Post(url, Body(TooWeak), admin), "Password", "The new password needs a capital letter, A to Z.");
            Refused(await Post(url, Body("Password2026!"), admin), "Password", "The new password is one of the most common ones.");
            Refused(await Post(url, Body("Khoury-Lamp-93"), admin), "Password", NewPassword.Personal);
            Expect(await Post(url, Body(Good), admin), 201);
        }
    }

    [Fact]
    public async Task Registering()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var email = $"{Unique("rania")}@{domain}";
        Task<Answer> Register(string password) => Post("/api/auth/register",
            new { email, password, fullName = "Rania Khoury", organizationId = uni, emailProof = ProofOf(email) });

        Refused(await Register("Zebra-Lamp-xx"), "Password", "The new password needs a number, 0 to 9.");
        Refused(await Register("Zebra-ض-Lamp-93"), "Password", "The letters of the new password must be English.");
        Refused(await Register("rania-Lamp-93"), "Password", NewPassword.Personal);
        Expect(await Register(Good), 201);
    }

    [Fact]
    public async Task Applying_with_an_id()
    {
        var university = await CreateOrganization("University");
        await using var site = new EmailApi(Api);
        var email = Unique("yara") + "@mail.test";

        var proof = await site.Proof(email);

        Refused(await site.Apply(email, university, proof, "Yara-Lamp-93"), "Password", NewPassword.Personal);
        Expect(await site.Apply(email, university, proof, Good), 201);
    }

    [Fact]
    public async Task Changing_and_resetting()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var student = await RegisterStudent(uni, domain, "Dana Mansour");
        Task<Answer> Change(string password) => Post("/api/auth/password", new { currentPassword = Password, newPassword = password }, student);

        Refused(await Change("Zebra-7"), "NewPassword", "The new password needs at least 8 characters.");
        Expect(await Change("Mansour-Lamp-93"), 400, NewPassword.Personal);
        Expect(await LoginRaw(student.Email, Password), 200);

        await using var site = new EmailApi(Api);
        Expect(await site.Call("/api/auth/password-reset", new { email = student.Email, language = "en" }), 200);
        var attempt = await WithDb(db => db.EmailConfirmations.Where(c => c.Email == student.Email).OrderByDescending(c => c.CreatedAt).Select(c => c.Id).FirstAsync());
        var code = FakeEmailSender.CodeIn(await site.Emails.WaitFor(student.Email));
        Task<Answer> Reset(string password, string with) => site.Call("/api/auth/password-reset/confirm", new { attemptId = attempt, code = with, newPassword = password });

        // Without the right code the answer says nothing about the name.
        Expect(await Reset("Mansour-Lamp-93", code == "000000" ? "111111" : "000000"), 400, "The code is not correct. Check it and try again.");
        Expect(await Reset("Mansour-Lamp-93", code), 400, NewPassword.Personal);
        Expect(await Reset(Good, code), 204); // the code was not used up
        Expect(await LoginRaw(student.Email, Good), 200);
    }

    /// <summary>The user's wish: existing accounts keep working.</summary>
    [Fact]
    public async Task A_password_from_before_the_standard_still_works()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var student = await RegisterStudent(uni, domain);
        await WithDb(db => db.Accounts.Where(a => a.Email == student.Email)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.PasswordHash, new PasswordService().Hash(TooWeak))));

        var signedIn = await Login(student.Email, TooWeak);
        Expect(await Post("/api/auth/refresh", new { refreshToken = signedIn.RefreshToken }), 200);
        Expect(await Post("/api/auth/password", new { currentPassword = TooWeak, newPassword = Good }, await Login(student.Email, TooWeak)), 200);
    }

    private static void Refused(Answer answer, string field, string message)
    {
        Expect(answer, 400);
        var errors = answer["errors"].EnumerateObject().ToDictionary(e => e.Name, e => e.Value.EnumerateArray().Select(v => v.GetString()!).ToArray());
        Assert.Equal([message], errors[field]);
    }

    private async Task<T> WithDb<T>(Func<AppDbContext, Task<T>> work)
    {
        using var scope = Api.Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}
