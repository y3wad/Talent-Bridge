using System.Net;
using Bunit;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using TalentBridge.Api;
using TalentBridge.Components.Pages.Admin;
using TalentBridge.Components.Pages.Company;
using TalentBridge.Components.Pages.Evaluator;
using TalentBridge.Components.Pages.Student;
using TalentBridge.Components.Pages.University;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>The Settings page of every role: the password and everything the role may do with two-step verification (D121).</summary>
public class SettingsTests
{
    private const string TwoFactor = "api/auth/2fa", Password = "api/auth/password", Setup = $"{TwoFactor}/setup", Confirm = $"{TwoFactor}/confirm",
        Renew = $"{TwoFactor}/recovery-codes", Disable = $"{TwoFactor}/disable";

    private static readonly string[] Codes = [.. Enumerable.Range(1, 10).Select(i => $"ABCD-{i:0000}")];

    private static StudentRig Student(bool on = false, int left = 10, string language = LanguageState.English) =>
        new StudentRig(language).Answer(TwoFactor, new TwoFactorStatusResponse(on, false, on ? left : 0));

    private static IRenderedComponent<T> Ready<T>(IRenderedComponent<T> page) where T : IComponent
    {
        page.WaitForAssertion(() => Assert.True(page.Has("#p-current") && page.Has("#two-step")));
        return page;
    }

    private static void Type<T>(IRenderedComponent<T> page, params (string Id, string Text)[] fields) where T : IComponent
    {
        foreach (var (id, text) in fields)
            page.Find($"#{id}").Change(text);
    }

    private static void Send<T>(IRenderedComponent<T> page, string card) where T : IComponent => page.Find($"#{card} form").Submit();

    private static void NewTokens(StudentRig rig) => rig.On(Password, _ =>
        FakeApi.Json(HttpStatusCode.OK, FakeApi.Tokens("access-2", "refresh-2", rig.Rig.Client.Time.Now.AddMinutes(15), Samples.Me)));

    // ---------- the password ----------

    [Fact]
    public void The_password_is_changed_and_this_session_goes_on()
    {
        using var rig = Student();
        NewTokens(rig);
        var page = Ready(rig.Open<Settings>());
        Assert.False(page.Has("#p-code"));

        Type(page, ("p-current", "the old one"), ("p-new", "The-New-One-7"), ("p-repeated", "The-New-One-7"));
        Send(page, "password");

        page.WaitForAssertion(() => Assert.Contains("Your password has been changed", page.Text("#password")));
        Assert.Equal(("the old one", "The-New-One-7", null), (rig.Sent(Password, "currentPassword"), rig.Sent(Password, "newPassword"), rig.Sent(Password, "code")));
        Assert.Equal("access-2", rig.Rig.Client.Session.Tokens!.AccessToken);
        Assert.All(new[] { "p-current", "p-new", "p-repeated" }, id => Assert.True(string.IsNullOrEmpty(page.Find($"#{id}").GetAttribute("value"))));
    }

    [Fact]
    public void Two_different_passwords_are_not_sent()
    {
        using var rig = Student();
        var page = Ready(rig.Open<Settings>());

        Type(page, ("p-current", "the old one"), ("p-new", "The-New-One-7"), ("p-repeated", "The-Mew-One-7"));
        Assert.Contains("The passwords do not match.", page.Text("#p-repeated-note"));
        Assert.Equal("true", page.Find("#p-repeated").GetAttribute("aria-invalid"));
        Send(page, "password");

        Assert.Empty(rig.Calls(Password));
    }

    [Fact]
    public void A_wrong_password_is_said_and_what_was_typed_stays()
    {
        using var rig = Student().Refuse(Password, HttpStatusCode.BadRequest, ApiTitles.WrongPassword);
        var page = Ready(rig.Open<Settings>());

        Type(page, ("p-current", "a wrong one"), ("p-new", "The-New-One-7"), ("p-repeated", "The-New-One-7"));
        Send(page, "password");

        page.WaitForAssertion(() => Assert.Contains(ApiTitles.WrongPassword, page.Text("#password .api-problem")));
        Assert.DoesNotContain("Your password has been changed", page.Text("#password"));
        Assert.Equal("The-New-One-7", page.Find("#p-new").GetAttribute("value"));
        Assert.Equal("access-1", rig.Rig.Client.Session.Tokens!.AccessToken);
    }

    [Fact]
    public void With_two_step_verification_the_change_needs_a_code()
    {
        using var rig = Student(on: true);
        NewTokens(rig);
        var page = Ready(rig.Open<Settings>());

        Type(page, ("p-current", "the old one"), ("p-new", "The-New-One-7"), ("p-repeated", "The-New-One-7"), ("p-code", "123 456"));
        Send(page, "password");

        page.WaitForAssertion(() => Assert.Contains("Your password has been changed", page.Text("#password")));
        Assert.Equal("123456", rig.Sent(Password, "code")); // apps show a space in the middle
    }

    /// <summary>It was turned on in another tab: the page did not ask for a code, the API does.</summary>
    [Fact]
    public void When_the_api_asks_for_a_code_the_field_appears()
    {
        using var rig = Student().Refuse(Password, HttpStatusCode.BadRequest, ApiTitles.CodeMissing);
        var page = Ready(rig.Open<Settings>());
        Type(page, ("p-current", "the old one"), ("p-new", "The-New-One-7"), ("p-repeated", "The-New-One-7"));
        rig.Answer(TwoFactor, new TwoFactorStatusResponse(true, false, 10));

        Send(page, "password");

        page.WaitForAssertion(() => Assert.True(page.Has("#p-code")));
        Assert.Contains(ApiTitles.CodeMissing, page.Text("#password .api-problem"));
        Assert.Equal("The-New-One-7", page.Find("#p-new").GetAttribute("value"));
        Assert.Contains("On", page.Text("#two-step .stage"));
    }

    [Fact]
    public void Too_many_tries_close_the_form_for_a_while()
    {
        using var rig = Student().On(Password, _ =>
        {
            var answer = FakeApi.Problem(HttpStatusCode.TooManyRequests, "Too many two-factor attempts for this account. Try again in 60 seconds.");
            answer.Headers.RetryAfter = new(TimeSpan.FromSeconds(60));
            return answer;
        });
        var page = Ready(rig.Open<Settings>());

        Type(page, ("p-current", "a wrong one"), ("p-new", "The-New-One-7"), ("p-repeated", "The-New-One-7"));
        Send(page, "password");

        page.WaitForAssertion(() => Assert.True(page.Find("#password button[type=submit]").HasAttribute("disabled")));
    }

    // ---------- two-step verification ----------

    [Fact]
    public void It_is_turned_on_with_the_password_and_the_first_code()
    {
        using var rig = Student().Answer(Setup, new TwoFactorSetupResponse("otpauth://totp/x", "JBSW Y3DP", "iVBORw0KGgo=", "TalentBridge", Samples.Me))
            .Answer(Confirm, new TwoFactorEnabledResponse(Codes, null));
        var page = Ready(rig.Open<Settings>());
        Assert.Equal("Off", Shown.Words(page.Find("#two-step .stage").TextContent));

        page.Find("#two-step .btn-primary").Click();
        Type(page, ("t-password", "my password"));
        Send(page, "two-step");
        page.WaitForAssertion(() => Assert.True(page.Has("#t-first")));
        Assert.Equal("my password", rig.Sent(Setup, "password"));
        Assert.Equal("data:image/png;base64,iVBORw0KGgo=", page.Find(".qr-box img").GetAttribute("src"));
        Assert.Contains("JBSW Y3DP", page.Text(".manual-key"));

        rig.Answer(TwoFactor, new TwoFactorStatusResponse(true, false, 10));
        Type(page, ("t-first", "123 456"));
        Send(page, "two-step");

        // the codes stay on the screen until they are saved, and the password form now asks for a code
        page.WaitForAssertion(() => Assert.Equal(Codes, page.FindAll(".recovery-codes code").Select(c => c.TextContent)));
        Assert.Equal("123456", rig.Sent(Confirm, "code"));
        page.WaitForAssertion(() => Assert.True(page.Has("#p-code")));
        Assert.True(page.Button("Done").HasAttribute("disabled"));
        page.Find(".saved-check input").Change(true);
        page.Button("Done").Click();

        Assert.Equal("On", Shown.Words(page.Find("#two-step .stage").TextContent));
        Assert.DoesNotContain(Codes[0], page.Markup);
    }

    [Fact]
    public void A_wrong_password_does_not_start_it()
    {
        using var rig = Student().Refuse(Setup, HttpStatusCode.BadRequest, "Password: not correct.");
        var page = Ready(rig.Open<Settings>());
        page.Find("#two-step .btn-primary").Click();

        Type(page, ("t-password", "a wrong one"));
        Send(page, "two-step");

        page.WaitForAssertion(() => Assert.Contains(ApiTitles.WrongPassword, page.Text("#two-step .api-problem")));
        page.Button("Cancel").Click();
        Assert.False(page.Has("#two-step .api-problem"));
        Assert.True(page.HasButton("Turn it on"));
    }

    [Fact]
    public void A_wrong_code_is_said_and_can_be_typed_again()
    {
        using var rig = Student().Answer(Setup, new TwoFactorSetupResponse("otpauth://totp/x", "JBSW Y3DP", "iVBORw0KGgo=", "TalentBridge", Samples.Me))
            .Refuse(Confirm, HttpStatusCode.BadRequest, "The code is not valid or was already used.");
        var page = Ready(rig.Open<Settings>());
        page.Find("#two-step .btn-primary").Click();
        Type(page, ("t-password", "my password"));
        Send(page, "two-step");
        page.WaitForAssertion(() => Assert.True(page.Has("#t-first")));

        Type(page, ("t-first", "000000"));
        Send(page, "two-step");

        page.WaitForAssertion(() => Assert.Contains("The code is not valid", page.Text("#two-step .api-problem")));
        Assert.True(page.Has(".qr-box"));
        Assert.True(string.IsNullOrEmpty(page.Find("#t-first").GetAttribute("value")));
    }

    [Fact]
    public void New_recovery_codes_need_a_code()
    {
        using var rig = Student(on: true, left: 6).Answer(Renew, new RecoveryCodesResponse(Codes));
        var page = Ready(rig.Open<Settings>());
        Assert.Contains("You have 6 recovery codes left.", page.Text("#two-step"));
        Assert.False(page.Has("#two-step .notice.warn"));

        page.Button("New recovery codes").Click();
        Type(page, ("t-renew", "123456"));
        Send(page, "two-step");

        page.WaitForAssertion(() => Assert.Equal(10, page.FindAll(".recovery-codes li").Count));
        Assert.Equal("123456", rig.Sent(Renew, "code"));
        Assert.Contains("The old ones no longer work.", page.Text("#two-step"));
        Assert.StartsWith("data:text/plain", page.Find(".recovery-keep a").GetAttribute("href"));
        Assert.Contains(Codes[9], Uri.UnescapeDataString(page.Find(".recovery-keep a").GetAttribute("href")!));
    }

    [Theory]
    [InlineData(4, false, "You have 4 recovery codes left.")]
    [InlineData(3, true, "You have 3 recovery codes left.")]
    [InlineData(1, true, "You have 1 recovery code left.")]
    [InlineData(0, true, "You have no recovery codes left.")]
    public void Few_recovery_codes_are_a_warning(int left, bool warns, string text)
    {
        using var rig = Student(on: true, left: left);
        var page = Ready(rig.Open<Settings>());

        Assert.Contains(text, page.Text("#two-step"));
        Assert.Equal(warns, page.Has("#two-step .notice.warn"));
    }

    [Fact]
    public void It_is_turned_off_with_the_password_and_a_code()
    {
        using var rig = Student(on: true).On(Disable, _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var page = Ready(rig.Open<Settings>());
        page.Button("Turn it off").Click();
        rig.Answer(TwoFactor, new TwoFactorStatusResponse(false, false, 0));

        Type(page, ("t-off-password", "my password"), ("t-off-code", "123456"));
        Send(page, "two-step");

        page.WaitForAssertion(() => Assert.Equal("Off", Shown.Words(page.Find("#two-step .stage").TextContent)));
        Assert.Equal(("my password", "123456"), (rig.Sent(Disable, "password"), rig.Sent(Disable, "code")));
        Assert.False(page.Has("#p-code"));
    }

    /// <summary>Another tab was faster: the page shows how it is now, and says why.</summary>
    [Fact]
    public void What_another_tab_did_is_shown()
    {
        using var rig = Student().Refuse(Setup, HttpStatusCode.Conflict, "Two-factor authentication is already on.");
        var page = Ready(rig.Open<Settings>());
        page.Find("#two-step .btn-primary").Click();
        rig.Answer(TwoFactor, new TwoFactorStatusResponse(true, false, 10));

        Type(page, ("t-password", "my password"));
        Send(page, "two-step");

        page.WaitForAssertion(() => Assert.Equal("On", Shown.Words(page.Find("#two-step .stage").TextContent)));
        Assert.Contains("already on", page.Text("#two-step .api-problem"));
    }

    // ---------- every role ----------

    public static TheoryData<string> OtherRoles => ["company", "university", "admin", "evaluator"];

    /// <summary>Only Admins cannot turn it off (D123).</summary>
    [Theory]
    [MemberData(nameof(OtherRoles))]
    public void Every_role_has_what_it_may_do(string role)
    {
        var required = role == "admin";
        var status = new TwoFactorStatusResponse(true, required, 10);
        var (text, turnOff, renew, password) = role switch
        {
            "company" => Read(new CompanyRig().Answer(TwoFactor, status), rig => rig.Open<CompanySettings>()),
            "university" => Read(new UniversityRig().Answer(TwoFactor, status), rig => rig.Open<UniversitySettings>()),
            "admin" => Read(new AdminRig().Answer(TwoFactor, status), rig => rig.Open<AdminSettings>()),
            _ => Read(new EvaluatorRig().Answer(TwoFactor, status), rig => rig.Open<EvaluatorSettings>()),
        };

        Assert.Equal((!required, true, true), (turnOff, renew, password));
        Assert.Contains(role switch
        {
            "admin" => "ask another platform admin to reset it",
            "evaluator" => "the sign-in page helps you with a code to your email",
            _ => "a platform admin resets it", // a representative who lost the phone (D108, D123)
        }, text);

        static (string, bool, bool, bool) Read<TRig, T>(TRig rig, Func<TRig, IRenderedComponent<T>> open) where TRig : SignedInRig<TRig> where T : IComponent
        {
            using (rig)
            {
                var page = Ready(open(rig));
                return (page.Text("#two-step"), page.HasButton("Turn it off"), page.HasButton("New recovery codes"), page.Has("#p-code"));
            }
        }
    }

    [Fact]
    public void Without_an_answer_the_card_can_try_again_and_the_rest_works()
    {
        using var rig = new StudentRig().Refuse(TwoFactor, HttpStatusCode.InternalServerError, "An unexpected error occurred.");
        var page = rig.Open<Settings>();
        page.WaitForAssertion(() => Assert.True(page.HasButton("Try again")));
        Assert.Contains(Samples.Me, page.Text("#account"));

        page.Find("#language input[value=ar]").Change(true);
        Assert.Equal(LanguageState.Arabic, rig.Rig.Language.Language);
        page.Find("#language input[value=en]").Change(true);

        rig.Answer(TwoFactor, new TwoFactorStatusResponse(false, false, 0));
        page.Button("Try again").Click();
        Ready(page);
    }

    [Theory]
    [InlineData(LanguageState.Arabic)]
    [InlineData(LanguageState.English)]
    public void Every_step_is_in_the_language_of_the_page(string language)
    {
        var texts = new List<string>();
        void Read(IRenderedComponent<Settings> page) => texts.AddRange(PageRig.Texts(page.Markup));
        using (var rig = Student(language: language).Answer(Setup, new TwoFactorSetupResponse("otpauth://totp/x", "2345 6789", "iVBORw0KGgo=", "TalentBridge", Samples.Me))
            .Answer(Confirm, new TwoFactorEnabledResponse(["1234-5678"], null)))
        {
            var page = Ready(rig.Open<Settings>());
            Type(page, ("p-new", "11111111"), ("p-repeated", "22222222"));
            Read(page);
            page.Find("#two-step .btn-primary").Click();
            Read(page);
            Type(page, ("t-password", "my password"));
            Send(page, "two-step");
            page.WaitForAssertion(() => Assert.True(page.Has("#t-first")));
            Read(page);
            Type(page, ("t-first", "123456"));
            Send(page, "two-step");
            page.WaitForAssertion(() => Assert.True(page.Has(".recovery-codes")));
            Read(page);
        }
        using (var rig = Student(on: true, left: 2, language: language))
        {
            var page = Ready(rig.Open<Settings>());
            Read(page);
            foreach (var form in new[] { 0, 1 })
            {
                page.FindAll("#two-step .form-buttons button")[form].Click();
                Read(page);
                page.FindAll("#two-step .form-buttons button")[1].Click(); // back
            }
        }

        string[] same = ["Python", "العربية", "English", "ع", "EN", "TalentBridge"]; // the names of the languages, in themselves
        var other = texts.Where(text => language == LanguageState.English
            ? RazorText.HasArabic(text)
            : text.Any(char.IsAsciiLetter) && !RazorText.HasArabic(text) && !text.Contains('@')).Where(text => !same.Contains(text.Trim())).Distinct().ToList();
        Assert.True(other.Count == 0, "In the other language:\n" + string.Join('\n', other));
    }
}
