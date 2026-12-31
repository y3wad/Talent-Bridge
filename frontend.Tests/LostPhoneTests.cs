using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using frontend.Tests.Infrastructure;
using TalentBridge.Api;
using TalentBridge.Auth;
using TalentBridge.Components.Pages.Student;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>Two-step verification is turned off for somebody who lost the phone and the recovery codes (D108), and the page that cancels it.</summary>
public class LostPhoneTests
{
    private const string Ask = "api/auth/2fa/reset", Confirm = "api/auth/2fa/reset/confirm", Cancel = "api/auth/2fa/reset/cancel";
    private const string Email = "sara@ju.example";
    private static readonly DateTimeOffset Morning = new(2026, 12, 30, 9, 0, 0, TimeSpan.Zero); // 12:00 in Amman
    private static readonly Guid Attempt = new("3fa85f64-5717-4562-b3fc-2c963f66afa6");

    private static FormRig Rig(string language = LanguageState.English)
    {
        var rig = new FormRig(language);
        rig.Api.On(Ask, _ => Json(new
            {
                attemptId = Attempt, email = Email, expiresAt = Now(rig).AddMinutes(15), resendAt = Now(rig).AddSeconds(60),
            }))
            .On(Confirm, r => Value(r, "code") == "123456" ? Json(new { takesEffectAt = Now(rig).AddHours(48) })
                : FakeApi.Problem(HttpStatusCode.BadRequest, "The code is not correct. Check it and try again."));
        return rig;
    }

    private static DateTime Now(FormRig rig) => rig.Client.Time.Now.UtcDateTime;
    private static HttpResponseMessage Json(object body) => FakeApi.Json(HttpStatusCode.OK, JsonSerializer.Serialize(body, JsonSerializerOptions.Web));
    private static string? Value(SeenRequest request, string name) => JsonDocument.Parse(request.Body).RootElement.GetProperty(name).GetString();
    private static string Text(IRenderedComponent<IComponent> page, string where = "section") =>
        string.Join(' ', page.Find(where).TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static TwoFactorChallengeResponse Challenge(FormRig rig, DateTime? takesEffectAt = null, DateTime? possibleFrom = null, bool self = true) =>
        new("Required", "two-factor-token", Now(rig).AddMinutes(5), Email, self ? Roles.Student : Roles.Representative,
            self ? new TwoFactorSelfReset(2880, takesEffectAt, possibleFrom) : null);

    /// <summary>The page as the sign-in page opens it.</summary>
    private static IRenderedComponent<LostPhone> Open(FormRig rig, TwoFactorChallengeResponse? challenge = null)
    {
        rig.Services.GetRequiredService<SignInService>().LostPhone = challenge ?? Challenge(rig);
        return rig.Render<LostPhone>();
    }

    private static IRenderedComponent<LostPhone> AskFor(FormRig rig)
    {
        var page = Open(rig);
        page.Find("button.btn-primary").Click();
        page.WaitForElement("#l-code");
        return page;
    }

    private static void Enter(IRenderedComponent<LostPhone> page, string code)
    {
        page.Find("#l-code").Change(code);
        page.Find("form").Submit();
    }

    private static IRenderedComponent<Login> AtTheCode(FormRig rig, TwoFactorChallengeResponse challenge)
    {
        rig.Api.On("api/auth/login", _ => Json(challenge));
        var login = rig.Render<Login>();
        login.Find("#email").Change(Email);
        login.Find("#password").Change("Passw0rd-1");
        login.Find("form").Submit();
        login.WaitForElement("#code");
        return login;
    }

    [Theory]
    [InlineData(LanguageState.Arabic, "48 ساعة", "وصل طلبك", "1 كانون الثاني 2027")]
    [InlineData(LanguageState.English, "48 hours", "We have received your request", "1 January 2027")]
    public void From_the_sign_in_over_the_code_to_the_time_when_it_is_turned_off(string language, string wait, string done, string day)
    {
        using var rig = Rig(language);
        rig.Client.Time.Advance(Morning - rig.Client.Time.Now);
        var login = AtTheCode(rig, Challenge(rig));
        login.Find("a[href=lost-phone]").Click();
        Assert.EndsWith("/lost-phone", rig.Nav.Uri);

        var page = rig.Render<LostPhone>();
        Assert.Contains(wait, Text(page));
        Assert.Equal(Email, page.Find(".sent-to").TextContent);
        Assert.DoesNotContain(rig.Api.Seen, r => r.Path == Ask); // reading the page sends nothing

        page.Find("button.btn-primary").Click();
        page.WaitForElement("#l-code");
        var asked = rig.Api.Seen.Single(r => r.Path == Ask);
        Assert.Equal(("two-factor-token", language), (asked.Bearer, Value(asked, "language")));

        Enter(page, " 123456 ");
        page.WaitForAssertion(() => Assert.Equal(done, page.Find("h1").TextContent));
        var confirmed = rig.Api.Seen.Single(r => r.Path == Confirm);
        Assert.Equal((Attempt.ToString(), "123456", language, null), (Value(confirmed, "attemptId"), Value(confirmed, "code"), Value(confirmed, "language"), confirmed.Bearer));
        Assert.Contains(day, Text(page, ".sent-to"));
        Assert.Contains("12:00", Text(page, ".sent-to"));
        Assert.Null(rig.KeptLostPhone.Stored);
    }

    [Fact]
    public void A_wrong_code_can_be_typed_again()
    {
        using var rig = Rig(LanguageState.Arabic);
        var page = AskFor(rig);
        Enter(page, "000000");
        page.WaitForAssertion(() => Assert.Equal("الرمز غير صحيح. تأكد منه وحاول مرة أخرى.", Text(page, ".api-problem strong")));
        Enter(page, "123456");
        page.WaitForAssertion(() => Assert.Equal("وصل طلبك", page.Find("h1").TextContent));
    }

    [Fact]
    public void A_new_code_can_be_asked_for_after_a_minute()
    {
        using var rig = Rig();
        var page = AskFor(rig);
        Assert.True(page.Find(".resend button").HasAttribute("disabled"));
        page.InvokeAsync(() => rig.Client.Time.Advance(TimeSpan.FromSeconds(61)));
        page.WaitForAssertion(() => Assert.False(page.Find(".resend button").HasAttribute("disabled")), TimeSpan.FromSeconds(10));
        page.Find(".resend button").Click();
        page.WaitForAssertion(() => Assert.Contains("We sent a new code.", Text(page, ".notice")));
        Assert.Equal(2, rig.Api.Seen.Count(r => r.Path == Ask));
    }

    [Fact]
    public void After_a_reload_the_code_can_still_be_entered_but_a_new_one_needs_the_password()
    {
        using var first = Rig();
        AskFor(first);
        using var rig = Rig();
        rig.KeptLostPhone.Stored = first.KeptLostPhone.Stored;
        var page = rig.Render<LostPhone>();
        Assert.Empty(page.FindAll(".resend"));
        Enter(page, "123456");
        page.WaitForAssertion(() => Assert.Equal("We have received your request", page.Find("h1").TextContent));
    }

    [Theory]
    [InlineData(null)]                // opened directly
    [InlineData(15)]                  // the code has expired
    public void Without_the_password_or_a_code_the_sign_in_comes_first(int? minutes)
    {
        using var rig = Rig();
        if (minutes is { } later)
        {
            using var first = Rig();
            AskFor(first);
            rig.KeptLostPhone.Stored = first.KeptLostPhone.Stored;
            rig.Client.Time.Advance(TimeSpan.FromMinutes(later));
        }
        rig.Render<LostPhone>();
        Assert.EndsWith("/login", rig.Nav.Uri);
    }

    [Fact]
    public void The_code_of_another_address_is_not_taken()
    {
        using var rig = Rig();
        rig.KeptLostPhone.Stored = new("omar@ju.example", Attempt, Now(rig).AddMinutes(10), Now(rig));
        Assert.Single(Open(rig).FindAll("ol.points"));
    }

    [Fact]
    public void When_the_sign_in_step_is_over_it_leads_back_with_the_address()
    {
        using var rig = Rig();
        rig.Api.On(Ask, _ => new HttpResponseMessage(HttpStatusCode.Unauthorized));
        var page = Open(rig);
        page.Find("button.btn-primary").Click();
        page.WaitForAssertion(() => Assert.Contains("Sign in again", Text(page, "a.btn-primary")));
        Assert.Empty(page.FindAll("button.btn-primary"));
        page.Find("a.btn-primary").Click();
        Assert.EndsWith("/login", rig.Nav.Uri);
        Assert.Equal(Email, rig.Render<Login>().Find("#email").GetAttribute("value"));
    }

    [Theory]
    [InlineData(LanguageState.Arabic)]
    [InlineData(LanguageState.English)]
    public void After_a_new_password_by_email_it_says_from_when_it_is_possible(string language)
    {
        using var rig = Rig(language);
        rig.Client.Time.Advance(Morning - rig.Client.Time.Now);
        var page = Open(rig, Challenge(rig, possibleFrom: Now(rig).AddDays(6)));
        Assert.Contains(language == LanguageState.English ? "5 January 2027, 12:00" : "5 كانون الثاني 2027، 12:00", Text(page, ".notice"));
        Assert.Empty(page.FindAll("button.btn-primary"));
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, "A reset of two-factor authentication was already asked for.")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "This is not possible yet: this site cannot send emails.")]
    public void A_refusal_is_said_in_Arabic(HttpStatusCode status, string title)
    {
        using var rig = Rig(LanguageState.Arabic);
        rig.Api.On(Ask, _ => FakeApi.Problem(status, title));
        var page = Open(rig);
        page.Find("button.btn-primary").Click();
        page.WaitForAssertion(() => Assert.Equal(ApiTitles.InArabic(title), Text(page, ".api-problem strong")));
    }

    [Theory]
    [InlineData(LanguageState.Arabic, "1 كانون الثاني 2027")]
    [InlineData(LanguageState.English, "1 January 2027")]
    public void The_sign_in_says_when_a_request_takes_effect(string language, string day)
    {
        using var rig = Rig(language);
        rig.Client.Time.Advance(Morning - rig.Client.Time.Now);
        var login = AtTheCode(rig, Challenge(rig, takesEffectAt: Now(rig).AddHours(48)));
        Assert.Contains(day, Text(login, ".notice"));
        Assert.Empty(login.FindAll("a[href=lost-phone]"));
    }

    [Fact]
    public void A_representative_or_an_Admin_is_sent_to_an_Admin()
    {
        using var rig = Rig();
        var login = AtTheCode(rig, Challenge(rig, self: false));
        Assert.Empty(login.FindAll("a[href=lost-phone]"));
        Assert.Contains("Ask a platform admin", Text(login, ".login-note"));
    }

    [Fact]
    public void Whoever_is_signed_in_goes_home()
    {
        using var rig = Rig();
        rig.Client.Session.SetAccount(new AccountInfo(Email, Roles.Student, "Sara", 1, null, null, false, null, null));
        rig.Render<LostPhone>();
        Assert.EndsWith("/dashboard", rig.Nav.Uri);
    }

    // ---------------------------------------------------------------- the link in the email

    private static IRenderedComponent<KeepTwoStep> OpenLink(FormRig rig, HttpStatusCode? refusal = null, string? token = "secret-1")
    {
        rig.Api.On(Cancel, _ => refusal is { } status ? FakeApi.Problem(status, "x") : new HttpResponseMessage(HttpStatusCode.NoContent));
        rig.Nav.NavigateTo(token is null ? "keep-two-step" : $"keep-two-step?token={token}");
        return rig.Render<KeepTwoStep>();
    }

    [Theory]
    [InlineData(LanguageState.Arabic, "يبقى التحقق بخطوتين مفعّلاً")]
    [InlineData(LanguageState.English, "Two-step verification stays on")]
    public void Opening_the_link_changes_nothing_and_the_button_cancels(string language, string kept)
    {
        using var rig = Rig(language);
        var page = OpenLink(rig);
        Assert.Empty(rig.Api.Seen); // mail scanners open links by themselves

        page.Find("button.btn-primary").Click();
        page.WaitForAssertion(() => Assert.Equal(kept, page.Find("h1").TextContent));
        var sent = Assert.Single(rig.Api.Seen);
        Assert.Equal(("secret-1", null), (Value(sent, "token"), sent.Bearer));
        Assert.Single(page.FindAll("a[href=forgot-password]"));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "This link doesn't work")]
    [InlineData(HttpStatusCode.Conflict, "Two-step verification is already off")]
    public void A_link_that_can_do_nothing_any_more_says_so(HttpStatusCode refusal, string title)
    {
        using var rig = Rig();
        var page = OpenLink(rig, refusal);
        page.Find("button.btn-primary").Click();
        page.WaitForAssertion(() => Assert.Equal(title, page.Find("h1").TextContent));
        Assert.Empty(page.FindAll("button.btn-primary"));
    }

    [Fact]
    public void Another_error_leaves_the_button_for_a_second_try()
    {
        using var rig = Rig();
        var page = OpenLink(rig, HttpStatusCode.InternalServerError);
        page.Find("button.btn-primary").Click();
        page.WaitForElement(".api-problem");
        Assert.False(page.Find("button.btn-primary").HasAttribute("disabled"));
    }

    [Fact]
    public void A_link_without_its_secret_offers_no_button()
    {
        using var rig = Rig();
        var page = OpenLink(rig, token: null);
        Assert.Equal("This link doesn't work", page.Find("h1").TextContent);
        Assert.Empty(page.FindAll("button.btn-primary"));
    }
}
