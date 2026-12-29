using System.Net;
using System.Text.Json;
using Bunit;
using frontend.Tests.Infrastructure;
using TalentBridge.Api;
using TalentBridge.Auth;
using TalentBridge.Components.Pages.Student;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>A forgotten password (D103): the address, the code from the email, the new password.</summary>
public class ForgotPasswordTests
{
    private const string Ask = "api/auth/password-reset";
    private const string Confirm = "api/auth/password-reset/confirm";
    private static readonly Guid Attempt = new("3fa85f64-5717-4562-b3fc-2c963f66afa6");

    private static FormRig Rig(string language = LanguageState.English)
    {
        var rig = new FormRig(language);
        rig.Api.On(Ask, r => FakeApi.Json(HttpStatusCode.OK, JsonSerializer.Serialize(new
            {
                attemptId = Attempt, email = Value(r, "email")!.ToLowerInvariant(),
                expiresAt = rig.Client.Time.Now.UtcDateTime.AddMinutes(15), resendAt = rig.Client.Time.Now.UtcDateTime.AddSeconds(60),
            })))
            .On(Confirm, r => Value(r, "code") == "123456" ? new HttpResponseMessage(HttpStatusCode.NoContent)
                : FakeApi.Problem(HttpStatusCode.BadRequest, "The code is not correct. Check it and try again."));
        return rig;
    }

    private static string? Value(SeenRequest request, string name) => JsonDocument.Parse(request.Body).RootElement.GetProperty(name).GetString();
    private static string Text(IRenderedComponent<ForgotPassword> page, string where = "section") => string.Join(' ', page.Find(where).TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static IRenderedComponent<ForgotPassword> AskFor(FormRig rig, string email = "Sara@ju.example")
    {
        var page = rig.Render<ForgotPassword>();
        page.Find("#f-email").Change(email);
        page.Find("form").Submit();
        page.WaitForElement("#f-code");
        return page;
    }

    private static void Fill(IRenderedComponent<ForgotPassword> page, string code = "123456", string password = "New-Passw0rd", string? again = null)
    {
        page.Find("#f-code").Change(code);
        page.Find("#f-new").Change(password);
        page.Find("#f-repeated").Change(again ?? password);
        page.Find("form").Submit();
    }

    [Theory]
    [InlineData(LanguageState.Arabic, "إن كان لهذا البريد حساب", "تغيّرت كلمة مرورك")]
    [InlineData(LanguageState.English, "If this address has an account", "Your password is changed")]
    public void The_code_and_a_new_password_and_then_the_sign_in_with_the_address_filled_in(string language, string sent, string done)
    {
        using var rig = Rig(language);
        var page = AskFor(rig);
        Assert.Equal(language, Value(rig.Api.Seen.Single(r => r.Path == Ask), "language"));
        Assert.Contains(sent, Text(page)); // it does not say that there is one
        Assert.Equal("sara@ju.example", page.Find(".sent-to").TextContent);

        Fill(page);
        page.WaitForAssertion(() => Assert.Equal(done, page.Find("h1").TextContent));
        var confirmed = rig.Api.Seen.Single(r => r.Path == Confirm);
        Assert.Equal((Attempt.ToString(), "123456", "New-Passw0rd"), (Value(confirmed, "attemptId"), Value(confirmed, "code"), Value(confirmed, "newPassword")));
        Assert.All(rig.Api.Seen, r => Assert.Null(r.Bearer));
        Assert.Equal("login", page.Find("a.btn").GetAttribute("href"));
        Assert.Null(rig.KeptReset.Stored);

        Assert.Equal("sara@ju.example", rig.Render<Login>().Find("#email").GetAttribute("value"));
    }

    [Fact]
    public void A_wrong_code_can_be_typed_again_and_the_passwords_stay()
    {
        using var rig = Rig(LanguageState.Arabic);
        var page = AskFor(rig);
        Fill(page, code: "000000");
        page.WaitForAssertion(() => Assert.Equal("الرمز غير صحيح. تأكد منه وحاول مرة أخرى.", Text(page, ".api-problem strong"))); // it says everything
        Assert.Equal("New-Passw0rd", page.Find("#f-new").GetAttribute("value"));
        page.Find("#f-code").Change(" 123456 ");
        page.Find("form").Submit();
        page.WaitForAssertion(() => Assert.Equal("تغيّرت كلمة مرورك", page.Find("h1").TextContent));
    }

    [Fact]
    public void Two_different_passwords_are_not_sent()
    {
        using var rig = Rig();
        var page = AskFor(rig);
        Fill(page, again: "Another-One-1");
        Assert.Equal("The two passwords are not the same.", Text(page, ".field-problem"));
        Assert.DoesNotContain(rig.Api.Seen, r => r.Path == Confirm);
    }

    [Fact]
    public void A_new_code_can_be_asked_for_after_a_minute()
    {
        using var rig = Rig();
        var page = AskFor(rig);
        Assert.True(page.Find(".resend button").HasAttribute("disabled"));
        page.InvokeAsync(() => rig.Client.Time.Advance(TimeSpan.FromSeconds(61)));
        page.WaitForAssertion(() => Assert.False(page.Find(".resend button").HasAttribute("disabled")), TimeSpan.FromSeconds(10)); // the button looks at the clock once a second
        page.Find(".resend button").Click();
        page.WaitForAssertion(() => Assert.Contains("A new code is on its way.", Text(page, ".notice")));
        Assert.Equal(2, rig.Api.Seen.Count(r => r.Path == Ask));
    }

    [Fact]
    public void After_a_reload_it_goes_on_at_the_code_until_that_has_expired()
    {
        using var first = Rig();
        AskFor(first);
        foreach (var (minutes, field) in new[] { (14, "#f-code"), (15, "#f-email") })
        {
            using var rig = Rig();
            rig.KeptReset.Stored = first.KeptReset.Stored;
            rig.Client.Time.Advance(TimeSpan.FromMinutes(minutes));
            var page = rig.Render<ForgotPassword>();
            Assert.Single(page.FindAll(field));
            if (minutes == 15)
                Assert.Equal("sara@ju.example", page.Find("#f-email").GetAttribute("value"));
        }
    }

    [Fact]
    public void The_address_can_be_changed_and_the_same_one_sends_no_second_email()
    {
        using var rig = Rig();
        var page = AskFor(rig);
        page.Find(".below button").Click();
        page.Find("form").Submit();
        page.WaitForElement("#f-code");
        Assert.Single(rig.Api.Seen, r => r.Path == Ask);
        page.Find(".below button").Click();
        page.Find("#f-email").Change("omar@ju.example");
        page.Find("form").Submit();
        page.WaitForAssertion(() => Assert.Equal("omar@ju.example", page.Find(".sent-to").TextContent));
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, "A new password cannot be set yet: this site cannot send emails.", "لا يمكن اختيار كلمة مرور جديدة بعد: لا يستطيع الموقع إرسال الرسائل.")]
    [InlineData(HttpStatusCode.TooManyRequests, "The site has sent all the emails it can send today. Try again in 5 hours.", "أرسل الموقع كل الرسائل التي يستطيع إرسالها اليوم.")]
    public void A_refusal_is_said_in_the_language_of_the_page(HttpStatusCode status, string title, string arabic)
    {
        using var rig = Rig(LanguageState.Arabic);
        rig.Api.On(Ask, _ =>
        {
            var answer = FakeApi.Problem(status, title);
            answer.Headers.RetryAfter = new(TimeSpan.FromHours(5));
            return answer;
        });
        var page = rig.Render<ForgotPassword>();
        page.Find("#f-email").Change("sara@ju.example");
        page.Find("form").Submit();
        page.WaitForAssertion(() => Assert.Equal(arabic, Text(page, ".api-problem strong")));
        Assert.Equal(status == HttpStatusCode.TooManyRequests, page.Find("button[type=submit]").HasAttribute("disabled"));
    }

    [Fact]
    public void The_sign_in_page_leads_there_with_the_address()
    {
        using var rig = Rig();
        var login = rig.Render<Login>();
        login.Find("#email").Change("sara@ju.example");
        login.Find("a.forgot").Click();
        Assert.EndsWith("/forgot-password", rig.Nav.Uri);
        Assert.Equal("sara@ju.example", rig.Render<ForgotPassword>().Find("#f-email").GetAttribute("value"));
    }

    [Fact]
    public void Whoever_is_signed_in_goes_home()
    {
        using var rig = Rig();
        rig.Client.Session.SetAccount(new AccountInfo("sara@ju.example", Roles.Student, "Sara", 1, null, null, false, null, null));
        rig.Render<ForgotPassword>();
        Assert.EndsWith("/dashboard", rig.Nav.Uri);
    }
}
