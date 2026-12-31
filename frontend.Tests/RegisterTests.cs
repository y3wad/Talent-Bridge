using System.Net;
using System.Text.Json;
using System.Threading.Channels;
using AngleSharp.Dom;
using Bunit;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using TalentBridge.Auth;
using TalentBridge.Components.Pages.Student;
using TalentBridge.Data;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>
/// Student registration (D98): a partner's student registers with the university email (flow 1), the others apply with
/// a picture of their university ID (flow 9). The chosen university decides. Before either, a code confirms the email
/// address (D100).
/// </summary>
public class RegisterTests
{
    private const string Universities = """
        [{"id":1,"name":"الجامعة الأردنية","isPartner":true,"emailDomain":"ju.example"},
         {"id":2,"name":"Yarmouk University","isPartner":false,"emailDomain":null},
         {"id":3,"name":"Petra University","isPartner":true,"emailDomain":"Petra.example"}]
        """;

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2];
    private static readonly byte[] WebP = [.. "RIFF"u8, 1, 2, 3, 4, .. "WEBP"u8, 1];
    private static readonly byte[] Heic = [0, 0, 0, 24, .. "ftypheic"u8, 0, 0, 0, 0];

    /// <summary>The page in a tab, with the API's answers.</summary>
    private sealed class Page : IDisposable
    {
        public FormRig Rig { get; }
        public IRenderedComponent<Register> View { get; }
        public FakeApi Api => Rig.Api;

        public Page(string address = "register", string language = LanguageState.English, Action<FormRig>? before = null)
        {
            Rig = new FormRig(language);
            var codes = 0;
            Api.On("api/auth/email-code", r => FakeApi.Json(HttpStatusCode.OK, JsonSerializer.Serialize(new
                {
                    attemptId = Attempt(++codes), email = Value(r, "email")!.ToLowerInvariant(),
                    expiresAt = Now.AddMinutes(15), resendAt = Now.AddSeconds(60),
                })))
               .On("api/auth/email-code/confirm", r => Value(r, "code") == "123456"
                    ? FakeApi.Json(HttpStatusCode.OK, JsonSerializer.Serialize(new { emailProof = "the-proof", email = "sara@ju.example", expiresAt = Now.AddHours(1) }))
                    : FakeApi.Problem(HttpStatusCode.BadRequest, "The code is not correct. Check it and try again."));
            Api.On("api/universities", _ => FakeApi.Json(HttpStatusCode.OK, Universities))
               .On("api/universities/1/colleges", _ => FakeApi.Json(HttpStatusCode.OK, """
                    [{"id":10,"name":"كلية تكنولوجيا المعلومات","majors":[{"id":100,"name":"علم الحاسوب","category":null},{"id":101,"name":"الأمن السيبراني","category":null}]},
                     {"id":11,"name":"كلية الهندسة","majors":[{"id":110,"name":"الهندسة المدنية","category":null}]}]
                    """))
               .On("api/universities/2/colleges", _ => FakeApi.Json(HttpStatusCode.OK, """[{"id":20,"name":"Science","majors":[{"id":200,"name":"Physics","category":null}]}]"""))
               .On("api/universities/3/colleges", _ => FakeApi.Json(HttpStatusCode.OK, "[]"))
               .On("api/auth/register", r => FakeApi.Json(HttpStatusCode.Created, $$"""{"email":"{{Value(r, "email")!.ToLowerInvariant()}}"}"""))
               .On("api/verifications", r => FakeApi.Json(HttpStatusCode.Created,
                    $$"""{"id":7,"email":"{{r.Form["Email"].Text}}","status":"Pending","submittedAt":"2026-12-28T10:00:00Z"}"""));
            before?.Invoke(Rig);
            Rig.Nav.NavigateTo(address);
            View = Rig.Render<Register>();
        }

        public Page Pick(string university) => Choose("#s-uni", university);
        public Page Choose(string field, string typed)
        {
            View.Find(field).Focus();
            View.Find(field).Input(typed);
            View.WaitForAssertion(() => Assert.NotEmpty(View.FindAll(".search-list li.active")));
            View.Find(field).KeyDown("Enter");
            return this;
        }

        public Page Email(string email) { View.Find("#s-email").Change(email); return this; }

        /// <summary>The first step: the address, and the code that was sent to it.</summary>
        public Page Confirm(string university, string email = "sara@ju.example")
        {
            Pick(university).Email(email).Send();
            View.WaitForElement("#s-code");
            return EnterCode();
        }

        public Page EnterCode(string code = "123456")
        {
            View.Find("#s-code").Change(code);
            Send();
            if (code == "123456")
                View.WaitForElement("#s-name");
            return this;
        }

        /// <summary>The second step.</summary>
        public Page Fill(string name = "Sara Ahmad", string password = "Correct-Horse-7", string? again = null)
        {
            View.Find("#s-name").Change(name);
            View.Find("#s-pass").Change(password);
            View.Find("#s-pass2").Change(again ?? password);
            return this;
        }

        public Page Attach(byte[] picture, string name = "id.jpg", string type = "image/jpeg")
        {
            View.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(picture, name, null, type));
            return this;
        }

        public Page Attach(IBrowserFile file)
        {
            View.InvokeAsync(() => View.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([file])));
            return this;
        }

        public Page Send() { View.Find("form").Submit(); return this; }

        /// <summary>The same tab after a reload: a new page with what the browser kept.</summary>
        public Page Reload(string address = "register", TimeSpan after = default)
        {
            var (kept, time) = (Rig.Kept.Stored, Rig.Client.Time.Now);
            return new Page(address, before: rig =>
            {
                rig.Kept.Stored = kept;
                rig.Client.Time.Advance(time + after - rig.Client.Time.Now);
            });
        }

        public static Guid Attempt(int number) => new(number, 0, 0, new byte[8]);
        private DateTime Now => Rig.Client.Time.Now.UtcDateTime;

        public string Title => View.Find("h1").TextContent;
        public string Text => View.Find(".auth-card").TextContent;
        public List<string> Problems => View.FindAll(".field-problem").Select(p => p.TextContent.Trim()).ToList();
        public string? Notice => View.FindAll(".notice").SingleOrDefault()?.TextContent.Trim();
        public bool AsksForPicture => View.FindAll("#s-image").Count > 0;
        public IElement Resend => View.Find(".resend button");
        public string Button => View.Find("button[type=submit]").TextContent.Trim();
        public int Sent => Api.Calls("api/auth/register").Count + Api.Calls("api/verifications").Count;
        public void WaitForTitle(string title) => View.WaitForAssertion(() => Assert.Equal(title, Title));
        public void Dispose() => Rig.Dispose();
    }

    /// <summary>A picture that comes in piece by piece, as over a slow connection.</summary>
    private sealed class ArrivingFile(long size) : Stream, IBrowserFile
    {
        private readonly Channel<byte[]> pieces = Channel.CreateUnbounded<byte[]>();

        public void Arrive(byte[] piece) => pieces.Writer.TryWrite(piece);
        public void End(Exception? why = null) => pieces.Writer.Complete(why);

        public string Name => "id.jpg";
        public DateTimeOffset LastModified => default;
        public long Size => size;
        public string ContentType => "image/jpeg";
        public Stream OpenReadStream(long maxAllowedSize, CancellationToken cancellationToken) => this;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        {
            if (!await pieces.Reader.WaitToReadAsync(ct))
                return 0;
            pieces.Reader.TryRead(out var piece);
            piece.CopyTo(buffer);
            return piece!.Length;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => size;
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private static string? Value(SeenRequest request, string field)
    {
        using var body = JsonDocument.Parse(request.Body);
        return body.RootElement.GetProperty(field) is { ValueKind: not JsonValueKind.Null } value ? value.ToString() : null;
    }

    // ---------- the university decides ----------

    [Fact]
    public void A_partner_asks_for_the_university_email_and_another_university_for_a_picture_of_the_id()
    {
        using var page = new Page();
        Assert.Equal(("Create a student account", "Send the confirmation code"), (page.Title, page.Button));

        page.Pick("الاردنيه");
        Assert.StartsWith("Your university is a partner", page.Notice);
        Assert.Contains("It ends in @ju.example", page.Text);

        page.Pick("Yarmouk");
        Assert.StartsWith("Your university is not a partner yet", page.Notice);
        Assert.Equal("Apply with your university ID", page.Title);
        Assert.DoesNotContain("@ju.example", page.Text);

        page.Confirm("Yarmouk", "sara@mail.example");
        Assert.Equal(("Apply with your university ID", "Send the application", true), (page.Title, page.Button, page.AsksForPicture));

        using var partner = new Page().Confirm("الأردنية");
        Assert.Equal(("Create a student account", "Create account", false), (partner.Title, partner.Button, partner.AsksForPicture));
        Assert.Equal(7, partner.View.FindAll("#s-pass-rules li").Count); // the password standard (D129)
    }

    [Fact]
    public void Apply_opens_the_same_form_until_a_partner_is_picked()
    {
        using var page = new Page("apply?from=login");
        Assert.Equal("Apply with your university ID", page.Title);

        page.Pick("Petra");

        Assert.Equal("Create a student account", page.Title);
    }

    [Fact]
    public void Between_the_two_addresses_the_form_follows_and_keeps_what_was_typed()
    {
        using var page = new Page("apply").Email("sara@ju.example");

        page.Rig.Nav.NavigateTo("register"); // the link in the header: the page itself stays
        page.WaitForTitle("Create a student account");
        Assert.Equal("sara@ju.example", page.View.Find("#s-email").GetAttribute("value"));

        page.Rig.Nav.NavigateTo("apply");
        page.WaitForTitle("Apply with your university ID");
        page.Rig.Nav.NavigateTo("login"); // on the way out nothing changes
        Assert.Equal("Apply with your university ID", page.Title);
    }

    [Fact]
    public void The_link_in_the_header_opens_an_empty_form_after_a_registration()
    {
        using var page = new Page().Confirm("الأردنية").Fill().Choose("#s-major", "الأمن").Send();
        page.WaitForTitle("Your account is ready");

        page.Rig.Nav.NavigateTo("register");

        page.WaitForTitle("Create a student account");
        Assert.Null(page.Notice);
        Assert.All(page.View.FindAll("input"), field => Assert.Equal("", field.GetAttribute("value") ?? ""));
        Assert.Empty(page.Confirm("الأردنية").Problems);
        Assert.All(page.View.FindAll("input"), field => Assert.Equal("", field.GetAttribute("value") ?? "")); // the name and the major too
    }

    [Fact]
    public void Changing_the_university_keeps_what_was_typed_but_not_the_major()
    {
        using var page = new Page().Confirm("الأردنية").Fill().Choose("#s-major", "الحاسوب");
        Assert.Equal("علم الحاسوب", page.View.Find("#s-major").GetAttribute("value"));

        page.View.Find(".confirmed .text-link").Click();
        page.Pick("Yarmouk").Send(); // the address is confirmed already: no second code
        page.View.WaitForElement("#s-major");

        Assert.Equal("", page.View.Find("#s-major").GetAttribute("value") ?? "");
        Assert.Equal(("Sara Ahmad", "Correct-Horse-7"), (page.View.Find("#s-name").GetAttribute("value"), page.View.Find("#s-pass").GetAttribute("value")));
        Assert.Contains("Yarmouk University", page.View.Find(".confirmed").TextContent);
        Assert.Single(page.Api.Calls("api/auth/email-code"));
    }

    [Fact]
    public void A_major_is_found_by_its_college_too_and_the_field_is_hidden_when_there_are_none()
    {
        using var page = new Page().Confirm("الأردنية");
        page.View.Find("#s-major").Focus();
        page.View.Find("#s-major").Input("الهندسه");
        Assert.Equal(["الهندسة المدنيةكلية الهندسة"], page.View.FindAll(".search-list li").Select(li => li.TextContent.Trim()));

        using var petra = new Page().Confirm("Petra", "sara@petra.example");
        Assert.Empty(petra.View.FindAll("#s-major"));
    }

    // ---------- step 1: a code confirms the email address (D100) ----------

    [Theory]
    [InlineData(LanguageState.English, "en")]
    [InlineData(LanguageState.Arabic, "ar")]
    public void A_code_is_sent_in_the_language_of_the_page_and_opens_the_second_step(string language, string sentAs)
    {
        using var page = new Page(language: language).Pick("الأردنية").Email(" Sara@JU.example ").Send();
        page.View.WaitForElement("#s-code");

        var asked = Assert.Single(page.Api.Calls("api/auth/email-code"));
        Assert.Equal(("Sara@JU.example", "1", sentAs, null), (Value(asked, "email"), Value(asked, "universityId"), Value(asked, "language"), asked.Bearer));
        Assert.Contains("sara@ju.example", page.View.Find("#s-code-note").TextContent);
        Assert.Contains(language == LanguageState.English ? "The code is valid for 15 minutes." : "الرمز صالح لمدة 15 دقيقة.", page.Text);
        Assert.Contains(language == LanguageState.English ? "spam or junk folder" : "غير المرغوبة", page.Text);
        Assert.Equal("s-code", LastCursorMove(page));
        Assert.Equal((0, true), (page.View.FindAll("#s-name").Count, page.Resend.HasAttribute("disabled")));

        page.EnterCode();

        var confirmed = Assert.Single(page.Api.Calls("api/auth/email-code/confirm"));
        Assert.Equal((Page.Attempt(1).ToString(), "123456"), (Value(confirmed, "attemptId"), Value(confirmed, "code")));
        Assert.Contains("sara@ju.example", page.View.Find(".confirmed").TextContent);
        Assert.Equal(0, page.Sent);
    }

    [Fact]
    public void A_university_that_is_not_in_the_list_is_not_named_when_the_code_is_asked_for()
    {
        using var page = new Page().Email("sara@mail.example");
        TypeUniversity(page, "Amman Academy");
        page.Send();
        page.View.WaitForElement("#s-code");

        Assert.Null(Value(page.Api.Calls("api/auth/email-code")[0], "universityId"));
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, "This email is already registered.", "This email is already registered.", true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "We could not send the email. Check the address and try again.", "We could not send the email. Check the address and try again.", false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "Registration is not possible yet: this site cannot send emails.", "Registration is not possible yet: this site cannot send emails.", false)]
    public void When_no_code_is_sent_the_page_says_why_and_stays(HttpStatusCode status, string title, string shown, bool leadsToSignIn)
    {
        using var page = new Page(before: rig => rig.Api.On("api/auth/email-code", _ => FakeApi.Problem(status, title)));
        page.Pick("الأردنية").Email("sara@ju.example").Send();

        page.View.WaitForAssertion(() => Assert.Contains(shown, page.Text));
        Assert.DoesNotContain("Something went wrong", page.Text);
        Assert.Equal(leadsToSignIn, page.View.FindAll(".form-error a").Count > 0);
        Assert.Equal((0, "sara@ju.example"), (page.View.FindAll("#s-code").Count, page.View.Find("#s-email").GetAttribute("value")));
        Assert.False(page.View.Find("button[type=submit]").HasAttribute("disabled"));
        Assert.Null(page.Rig.Kept.Stored);
    }

    [Fact]
    public void Too_many_codes_show_how_long_to_wait()
    {
        using var page = new Page(language: LanguageState.Arabic, before: rig => rig.Api.On("api/auth/email-code",
            _ => TooMany("Too many codes for this email address. Try again in 5 hours.", TimeSpan.FromHours(5))));
        page.Pick("الأردنية").Email("sara@ju.example").Send();

        page.View.WaitForAssertion(() => Assert.Contains("أُرسلت رموز كثيرة إلى هذا البريد.", page.Text));
        Assert.Contains("يمكنك المحاولة بعد 5 ساعات.", page.Text);
        Assert.True(page.View.Find("button[type=submit]").HasAttribute("disabled"));
    }

    [Fact]
    public void A_wrong_code_can_be_tried_again()
    {
        using var page = new Page().Pick("الأردنية").Email("sara@ju.example").Send();
        page.View.WaitForElement("#s-code");

        page.EnterCode("654321");
        page.View.WaitForAssertion(() => Assert.Contains("The code is not correct. Check it and try again.", page.Text));
        Assert.DoesNotContain("The request was not accepted", page.Text);
        Assert.Empty(page.View.FindAll("#s-name"));

        page.EnterCode();
        Assert.Equal("Create a student account", page.Title);
    }

    [Fact]
    public void A_new_code_can_be_asked_for_after_a_minute_and_replaces_the_first()
    {
        using var page = new Page().Pick("الأردنية").Email("sara@ju.example").Send();
        page.View.WaitForElement("#s-code");
        Assert.Contains("in 60 seconds", page.Resend.TextContent);
        page.View.Find("#s-code").Change("111111");

        page.Rig.Client.Time.Advance(TimeSpan.FromSeconds(61));
        page.View.Render();
        page.View.WaitForAssertion(() => Assert.False(page.Resend.HasAttribute("disabled")), TimeSpan.FromSeconds(3));
        page.Resend.Click();

        page.View.WaitForAssertion(() => Assert.Contains("We sent a new code.", page.Text));
        Assert.Equal("", page.View.Find("#s-code").GetAttribute("value") ?? "");
        Assert.True(page.Resend.HasAttribute("disabled"));
        page.EnterCode();
        Assert.Equal(Page.Attempt(2).ToString(), Value(page.Api.Calls("api/auth/email-code/confirm")[0], "attemptId"));
    }

    [Fact]
    public void When_no_new_code_can_be_sent_the_first_one_can_still_be_entered()
    {
        using var page = new Page().Pick("الأردنية").Email("sara@ju.example").Send();
        page.View.WaitForElement("#s-code");
        page.Rig.Client.Time.Advance(TimeSpan.FromSeconds(61));
        page.Api.On("api/auth/email-code", _ => TooMany("The site has sent all the emails it can send today. Try again in 3 hours.", TimeSpan.FromHours(3)));
        page.View.WaitForAssertion(() => Assert.False(page.Resend.HasAttribute("disabled")), TimeSpan.FromSeconds(3));
        page.Resend.Click();

        page.View.WaitForAssertion(() => Assert.Contains("The site has sent all the emails it can send today.", page.Text));
        Assert.DoesNotContain("Too many attempts", page.Text);
        Assert.Contains("in 3 hours", page.Resend.TextContent);
        page.EnterCode();
        Assert.Equal("Create a student account", page.Title);
    }

    [Fact]
    public void The_address_can_be_corrected()
    {
        using var page = new Page().Pick("الأردنية").Email("sarra@ju.example").Send();
        page.View.WaitForElement("#s-code");

        page.View.Find(".auth-switch .text-link").Click();
        Assert.Equal(("sarra@ju.example", "الجامعة الأردنية"), (page.View.Find("#s-email").GetAttribute("value"), page.View.Find("#s-uni").GetAttribute("value")));
        page.Send(); // nothing was changed: back to the code that is on its way
        page.View.WaitForElement("#s-code");
        Assert.Single(page.Api.Calls("api/auth/email-code"));

        page.View.Find(".auth-switch .text-link").Click();
        page.Email("sara@ju.example").Send();
        page.View.WaitForAssertion(() => Assert.Contains("sara@ju.example", page.View.Find("#s-code-note").TextContent));
        page.EnterCode();
        Assert.Equal(Page.Attempt(2).ToString(), Value(page.Api.Calls("api/auth/email-code/confirm")[0], "attemptId"));
    }

    [Fact]
    public void Five_minutes_later_or_after_a_reload_it_goes_on_at_the_code()
    {
        using var before = new Page().Pick("الأردنية").Email("sara@ju.example").Send();
        before.View.WaitForElement("#s-code");

        using var page = before.Reload(after: TimeSpan.FromMinutes(5));

        Assert.Equal("Confirm your email", page.Title);
        Assert.Contains("sara@ju.example", page.View.Find("#s-code-note").TextContent);
        Assert.Contains("The code is valid for 10 minutes.", page.Text);
        Assert.False(page.Resend.HasAttribute("disabled"));
        page.EnterCode().Fill().Choose("#s-major", "الأمن").Send();
        page.WaitForTitle("Your account is ready");
        Assert.Equal("the-proof", Value(page.Api.Calls("api/auth/register")[0], "emailProof"));
    }

    [Fact]
    public void After_a_reload_in_the_second_step_the_address_stays_confirmed()
    {
        using var before = new Page().Confirm("Yarmouk", "sara@mail.example").Fill();

        using var page = before.Reload("apply", TimeSpan.FromMinutes(20));

        Assert.Equal(("Apply with your university ID", true), (page.Title, page.AsksForPicture));
        page.Fill().Choose("#s-major", "phys").Attach(Jpeg).Send();
        page.WaitForTitle("We have received your application");
        Assert.Empty(page.Api.Calls("api/auth/email-code"));
        Assert.Null(page.Rig.Kept.Stored); // nothing is left for the next person at this computer
    }

    [Fact]
    public void After_the_code_has_run_out_a_reload_starts_again_with_the_address_filled_in()
    {
        using var before = new Page().Pick("الأردنية").Email("sara@ju.example").Send();
        before.View.WaitForElement("#s-code");

        using var page = before.Reload(after: TimeSpan.FromMinutes(16));

        Assert.Equal(("Create a student account", "sara@ju.example", "الجامعة الأردنية"),
            (page.Title, page.View.Find("#s-email").GetAttribute("value"), page.View.Find("#s-uni").GetAttribute("value")));
        page.Send();
        page.View.WaitForElement("#s-code");
        Assert.Single(page.Api.Calls("api/auth/email-code"));
    }

    [Theory]
    [InlineData(true)]  // the page knows it, so no picture is sent for nothing
    [InlineData(false)] // the API says it
    public void A_confirmation_that_has_run_out_is_asked_for_again_and_the_form_is_kept(bool known)
    {
        using var page = new Page(before: rig => rig.Api.On("api/auth/register", _ => FakeApi.Problem(HttpStatusCode.Forbidden, "The confirmation of your email address has expired. Confirm it again.")))
            .Confirm("الأردنية").Fill();
        if (known)
            page.Rig.Client.Time.Advance(TimeSpan.FromMinutes(61));
        page.Send();

        page.View.WaitForElement("#s-email");
        Assert.Contains("The confirmation of your email address has expired. Confirm it again.", page.Text);
        Assert.DoesNotContain("You are not allowed", page.Text);
        Assert.Equal((known ? 0 : 1, null), (page.Sent, page.Rig.Kept.Stored));

        page.Send();
        page.View.WaitForElement("#s-code");
        page.EnterCode();
        Assert.Equal(("Sara Ahmad", "Correct-Horse-7"), (page.View.Find("#s-name").GetAttribute("value"), page.View.Find("#s-pass").GetAttribute("value")));
        Assert.Equal(2, page.Api.Calls("api/auth/email-code").Count);
    }

    private static HttpResponseMessage TooMany(string title, TimeSpan wait)
    {
        var answer = FakeApi.Problem(HttpStatusCode.TooManyRequests, title);
        answer.Headers.RetryAfter = new(wait);
        return answer;
    }

    private static void TypeUniversity(Page page, string name)
    {
        page.View.Find("#s-uni").Focus();
        page.View.Find("#s-uni").Input(name);
        page.View.Find("#s-uni").Blur();
    }

    // ---------- flow 1: the university email ----------

    [Fact]
    public void A_partner_student_registers_and_goes_on_to_sign_in()
    {
        using var page = new Page().Confirm("الأردنية", " Sara@JU.example ").Fill().Choose("#s-major", "الأمن").Send();
        page.WaitForTitle("Your account is ready");

        var sent = Assert.Single(page.Api.Calls("api/auth/register"));
        Assert.Equal(("sara@ju.example", "Correct-Horse-7", "Sara Ahmad", "1", "101", "the-proof"),
            (Value(sent, "email"), Value(sent, "password"), Value(sent, "fullName"), Value(sent, "organizationId"), Value(sent, "majorId"), Value(sent, "emailProof")));
        Assert.Equal((null, "203.0.113.7"), (sent.Bearer, sent.ForwardedFor));
        Assert.Contains("sara@ju.example", page.Text);
        Assert.Equal("login", page.View.Find(".done a").GetAttribute("href"));
        Assert.Equal(2, page.Rig.JSInterop.Invocations.Count(call => call.Identifier == "tb.showResult")); // read out and in sight, like the second step

        var signIn = page.Rig.Render<Login>();
        Assert.Equal("sara@ju.example", signIn.Find("#email").GetAttribute("value"));
        Assert.Null(page.Rig.Services.GetRequiredService<SignInService>().NewEmail); // only once
    }

    [Fact]
    public void The_major_is_optional()
    {
        using var page = new Page().Confirm("الأردنية").Fill().Send();
        page.WaitForTitle("Your account is ready");

        Assert.Null(Value(page.Api.Calls("api/auth/register")[0], "majorId"));
    }

    [Theory]
    [InlineData("sara@gmail.example")]
    [InlineData("sara@std.ju.example")]
    [InlineData("sara@notju.example")]
    public void Another_email_domain_is_not_sent(string email)
    {
        using var page = new Page().Pick("الأردنية").Email(email);
        Assert.Equal(["Your email must end in @ju.example"], page.Problems); // already when the field is left

        page.Send();

        Assert.Empty(page.Api.Calls("api/auth/email-code"));
        Assert.Contains(page.Rig.JSInterop.Invocations, call => call.Identifier == "tb.focusProblem");
    }

    [Fact]
    public void The_domain_is_compared_without_capitals()
    {
        using var page = new Page().Confirm("Petra", "SARA@petra.EXAMPLE").Fill().Send();

        page.WaitForTitle("Your account is ready");
    }

    [Fact]
    public void Different_passwords_and_an_empty_name_are_not_sent()
    {
        using var page = new Page().Confirm("الأردنية").Fill(name: "   ", again: "correct house").Send();

        Assert.Equal(["Enter your full name.", "The passwords do not match."], page.Problems);
        page.Fill(name: "   ").Send();
        Assert.Equal(["Enter your full name."], page.Problems);
        page.Fill(again: "correct house").Send();
        Assert.Equal(["The passwords do not match."], page.Problems);
        Assert.Equal(0, page.Sent);
        page.Fill().Send();
        page.WaitForTitle("Your account is ready");
    }

    [Fact]
    public void A_typed_but_unpicked_university_or_major_is_not_sent()
    {
        using var page = new Page().Email("sara@ju.example");
        TypeUniversity(page, "University");
        page.Send();
        Assert.Equal("Choose from the list.", Assert.Single(page.Problems));
        Assert.Empty(page.Api.Calls("api/auth/email-code"));

        page.Confirm("الأردنية").Fill();
        page.View.Find("#s-major").Focus();
        page.View.Find("#s-major").Input("nothing like it");
        page.View.Find("#s-major").Blur();
        page.Send();
        Assert.Equal((0, "Choose from the list."), (page.Sent, Assert.Single(page.Problems)));
    }

    [Fact]
    public void An_email_that_is_already_registered_leads_to_sign_in_and_keeps_the_form()
    {
        using var page = new Page(language: LanguageState.Arabic, before: rig =>
            rig.Api.On("api/auth/register", _ => FakeApi.Problem(HttpStatusCode.Conflict, "This email is already registered.")));
        page.Confirm("الأردنية").Fill().Send();

        page.View.WaitForAssertion(() => Assert.Contains("هذا البريد مسجّل من قبل.", page.Text));
        Assert.DoesNotContain("already registered", page.Text);
        Assert.Equal("login", page.View.Find(".form-error a").GetAttribute("href"));
        Assert.Equal("Sara Ahmad", page.View.Find("#s-name").GetAttribute("value"));
        Assert.False(page.View.Find("button[type=submit]").HasAttribute("disabled"));
    }

    [Fact]
    public void After_too_many_attempts_the_button_waits()
    {
        using var page = new Page(before: rig => rig.Api.On("api/auth/register", _ =>
        {
            var answer = FakeApi.Problem(HttpStatusCode.TooManyRequests, "Too many registration attempts for this email. Try again in 3 minutes.");
            answer.Headers.RetryAfter = new(TimeSpan.FromMinutes(3));
            return answer;
        }));
        page.Confirm("الأردنية").Fill().Send();

        page.View.WaitForAssertion(() => Assert.True(page.View.Find("button[type=submit]").HasAttribute("disabled")));
        Assert.Contains("You can try again in 3 minutes.", page.Text);
    }

    [Fact]
    public async Task Sending_twice_quickly_sends_once()
    {
        var answer = new TaskCompletionSource<HttpResponseMessage>();
        using var page = new Page(before: rig => rig.Api.OnAsync("api/auth/register", (_, _) => answer.Task));
        page.Confirm("الأردنية").Fill();

        var first = page.View.Find("form").SubmitAsync();
        var second = page.View.Find("form").SubmitAsync(); // before the button is drawn as disabled
        page.View.WaitForAssertion(() => Assert.Equal("Sending...", page.Button));
        answer.SetResult(FakeApi.Json(HttpStatusCode.Created, """{"email":"sara@ju.example"}"""));
        await Task.WhenAll(first, second);

        page.WaitForTitle("Your account is ready");
        Assert.Equal(1, page.Sent);
    }

    // ---------- flow 9: the university ID ----------

    [Theory]
    [InlineData("image/jpeg")]
    [InlineData("image/png")]
    [InlineData("image/webp")]
    public void Another_universitys_student_applies_with_a_picture_of_the_id(string type)
    {
        var picture = type switch { "image/png" => Png, "image/webp" => WebP, _ => Jpeg };
        using var page = new Page().Confirm("Yarmouk", "sara@mail.example").Fill().Choose("#s-major", "phys")
            .Attach(picture, "Sara's card, 0791234567", type);
        Assert.Contains("Sara's card, 0791234567", page.Text);

        page.Send();
        page.WaitForTitle("We have received your application");

        var sent = Assert.Single(page.Api.Calls("api/verifications")).Form;
        Assert.Equal(["Email", "EmailProof", "FullName", "Language", "MajorId", "Password", "Proof", "UniversityId"], sent.Keys.Order());
        Assert.Equal(("sara@mail.example", "the-proof", "Sara Ahmad", "Correct-Horse-7", "2", "200"),
            (sent["Email"].Text, sent["EmailProof"].Text, sent["FullName"].Text, sent["Password"].Text, sent["UniversityId"].Text, sent["MajorId"].Text));
        Assert.Equal((type, "id-image"), (sent["Proof"].Type, sent["Proof"].FileName)); // the file's own name stays here
        Assert.Equal(picture, sent["Proof"].Bytes);
        Assert.Contains("To see the result, sign in with this email", page.Text);
        Assert.Empty(page.Api.Calls("api/auth/register"));
    }

    [Fact]
    public void A_university_that_is_not_in_the_list_is_sent_by_its_typed_name()
    {
        using var page = new Page().Email("sara@mail.example");
        TypeUniversity(page, "  Amman   Academy ");
        page.Send();
        page.View.WaitForElement("#s-code");
        page.EnterCode().Fill().Attach(Jpeg).Send();
        page.WaitForTitle("We have received your application");

        var sent = page.Api.Calls("api/verifications")[0].Form;
        Assert.Equal("Amman Academy", sent["NewUniversityName"].Text);
        Assert.False(sent.ContainsKey("UniversityId") || sent.ContainsKey("MajorId"));
    }

    [Fact]
    public void An_application_without_a_picture_is_not_sent()
    {
        using var page = new Page("apply").Confirm("Yarmouk", "sara@mail.example").Fill();
        Assert.Empty(page.Problems);

        page.Send();

        Assert.Equal((0, "Attach a picture of your university ID."), (page.Sent, Assert.Single(page.Problems)));
        Assert.Equal("true", page.View.Find("#s-image").GetAttribute("aria-invalid"));
        page.Attach(Jpeg);
        Assert.Empty(page.Problems);
    }

    [Fact]
    public void A_picture_over_5_MB_is_refused_before_it_is_sent()
    {
        using var page = new Page("apply").Confirm("Yarmouk", "sara@mail.example").Attach([.. Jpeg, .. new byte[PickedImage.MaxBytes]]);

        Assert.StartsWith("The picture is larger than 5 MB.", Assert.Single(page.Problems));
        page.Attach([.. Jpeg, .. new byte[PickedImage.MaxBytes - Jpeg.Length]]); // exactly 5 MB
        Assert.Empty(page.Problems);
        Assert.Contains("5.0 MB", page.Text);
    }

    [Theory]
    [InlineData("application/pdf")]
    [InlineData("image/heic")]
    [InlineData("image/svg+xml")]
    public void Another_type_of_file_is_refused_at_once(string type)
    {
        using var page = new Page("apply").Confirm("Yarmouk", "sara@mail.example").Attach(Heic, "id", type);

        Assert.StartsWith("This type of file is not accepted.", Assert.Single(page.Problems));
    }

    [Fact]
    public void The_cursor_stays_at_a_refused_picture_although_a_field_above_has_a_problem_too()
    {
        using var page = new Page("apply").Confirm("Yarmouk", "sara@mail.example").Fill(again: "correct house");

        page.Attach(Heic, "id", "application/pdf");
        Assert.Equal(2, page.Problems.Count);
        Assert.Equal("s-image", LastCursorMove(page));

        page.Send(); // now the first problem is the right one
        Assert.Null(LastCursorMove(page));
    }

    private static object? LastCursorMove(Page page) =>
        page.Rig.JSInterop.Invocations.Last(call => call.Identifier == "tb.focusProblem").Arguments.Single();

    [Fact]
    public void A_file_that_only_has_the_name_of_a_picture_is_not_sent()
    {
        using var page = new Page("apply").Confirm("Yarmouk", "sara@mail.example").Fill().Attach(Heic, "id.jpg", "image/jpeg").Send();

        page.View.WaitForAssertion(() => Assert.StartsWith("This type of file is not accepted.", Assert.Single(page.Problems)));
        Assert.Equal((0, "Send the application"), (page.Sent, page.Button));
        page.Attach(Jpeg).Send();
        page.WaitForTitle("We have received your application");
    }

    [Fact]
    public async Task The_button_counts_while_the_picture_is_on_its_way()
    {
        var file = new ArrivingFile(1000);
        var answer = new TaskCompletionSource<HttpResponseMessage>();
        using var page = new Page("apply", before: rig => rig.Api.OnAsync("api/verifications", (_, _) => answer.Task));
        page.Confirm("Yarmouk", "sara@mail.example").Fill().Attach(file);
        var sending = page.View.Find("form").SubmitAsync();
        Assert.Equal("Sending...", page.Button);

        file.Arrive([.. Jpeg, .. new byte[243]]);
        page.View.WaitForAssertion(() => Assert.Equal("Uploading the picture... 25%", page.Button));
        file.Arrive(new byte[550]);
        page.View.WaitForAssertion(() => Assert.Equal("Uploading the picture... 80%", page.Button));
        Assert.Contains("Keep the page open.", page.Text);
        file.Arrive(new byte[200]);
        file.End();
        page.View.WaitForAssertion(() => Assert.Equal("Sending...", page.Button)); // the API checks the picture now, up to 30 seconds
        answer.SetResult(FakeApi.Json(HttpStatusCode.Created, """{"id":7,"email":"sara@mail.example","status":"Pending","submittedAt":"2026-12-28T10:00:00Z"}"""));
        await sending;

        page.WaitForTitle("We have received your application");
        var sent = page.Api.Calls("api/verifications")[0].Form;
        Assert.Equal((1000, "en"), (sent["Proof"].Bytes.Length, sent["Language"].Text)); // of the email with the result
    }

    [Fact]
    public async Task A_picture_that_cannot_be_read_is_asked_for_again()
    {
        var file = new ArrivingFile(1000);
        using var page = new Page("apply").Confirm("Yarmouk", "sara@mail.example").Fill().Attach(file);
        var sending = page.View.Find("form").SubmitAsync();
        file.Arrive([.. Jpeg, .. new byte[493]]);
        file.End(new IOException("The file was moved."));
        await sending;

        page.View.WaitForAssertion(() => Assert.Equal("The picture could not be read. Choose it again.", Assert.Single(page.Problems)));
        Assert.Equal((0, "Send the application"), (page.Sent, page.Button));

        file = new ArrivingFile(Jpeg.Length);
        sending = page.Attach(file).View.Find("form").SubmitAsync();
        Assert.Equal("Sending...", page.Button); // the count starts again
        file.Arrive(Jpeg);
        file.End();
        await sending;
        page.WaitForTitle("We have received your application");
    }

    [Fact]
    public void An_application_that_is_already_waiting_leads_to_sign_in()
    {
        using var page = new Page(language: LanguageState.Arabic, before: rig => rig.Api.On("api/verifications",
            _ => FakeApi.Problem(HttpStatusCode.Conflict, "An application for this email is already waiting for review.")));
        page.Confirm("Yarmouk", "sara@mail.example").Fill().Attach(Jpeg).Send();

        page.View.WaitForAssertion(() => Assert.Contains("لهذا البريد طلب قيد المراجعة.", page.Text));
        Assert.Contains("لمعرفة حالة طلبك", page.View.Find(".form-error").TextContent);
        Assert.Contains("id.jpg", page.Text); // the picture stays for the next try
    }

    // ---------- the lists ----------

    [Fact]
    public void The_whole_list_is_loaded_once_and_searched_here()
    {
        using var page = new Page().Pick("Yarmouk").Pick("Petra");

        Assert.Equal("?limit=50&search=", Assert.Single(page.Api.Calls("api/universities")).Query);
    }

    [Fact]
    public void With_more_universities_than_one_answer_holds_the_api_searches()
    {
        using var page = new Page(before: rig => rig.Api.On("api/universities", r => FakeApi.Json(HttpStatusCode.OK, r.Query.EndsWith("search=")
            ? JsonSerializer.Serialize(Enumerable.Range(1, 50).Select(i => new { id = 1000 + i, name = $"University {i}", isPartner = false, emailDomain = (string?)null }))
            : """[{"id":2,"name":"Yarmouk University","isPartner":false,"emailDomain":null}]""")));
        page.View.Find("#s-uni").Focus();
        Assert.Equal("Type more to narrow the list", page.View.FindAll(".search-list li")[^1].TextContent.Trim());

        page.View.Find("#s-uni").Input("y");
        page.View.Find("#s-uni").Input("yarmouk & co");
        page.View.WaitForAssertion(() => Assert.Contains("Yarmouk University", page.View.Find(".search-list").TextContent), TimeSpan.FromSeconds(3));

        // only the last text was asked for, not every letter
        Assert.Equal(["?limit=50&search=", "?limit=50&search=yarmouk & co"], page.Api.Calls("api/universities").Select(c => c.Query));
    }

    [Fact]
    public void Majors_that_arrive_after_another_university_was_picked_are_dropped()
    {
        var late = new TaskCompletionSource<HttpResponseMessage>();
        using var page = new Page(before: rig => rig.Api.OnAsync("api/universities/1/colleges", (_, _) => late.Task));
        page.Pick("الأردنية").Confirm("Yarmouk", "sara@mail.example");

        var drawn = page.View.RenderCount;
        late.SetResult(FakeApi.Json(HttpStatusCode.OK, """[{"id":10,"name":"IT","majors":[{"id":100,"name":"Networks","category":null}]}]"""));
        page.View.WaitForState(() => page.View.RenderCount > drawn); // the page has handled the late answer
        page.View.Find("#s-major").Focus();

        Assert.Equal(["PhysicsScience"], page.View.FindAll(".search-list li").Select(li => li.TextContent.Trim()));
    }

    [Fact]
    public void Majors_that_cannot_be_loaded_do_not_stop_the_registration()
    {
        using var page = new Page(before: rig => rig.Api.On("api/universities/1/colleges", _ => FakeApi.Problem(HttpStatusCode.InternalServerError, "Oops")));
        page.Confirm("الأردنية").Fill();
        Assert.Contains("The majors could not be loaded.", page.Text);

        page.Send();

        page.WaitForTitle("Your account is ready");
    }

    // ---------- around the form ----------

    [Fact]
    public async Task Somebody_who_is_signed_in_goes_to_their_own_page()
    {
        using var rig = new FormRig();
        await rig.Client.SignInAsync();

        rig.Render<Register>();

        Assert.EndsWith("/dashboard", rig.Nav.Uri);
    }

    [Fact]
    public void Switching_the_language_keeps_the_form_and_changes_the_messages()
    {
        using var page = new Page().Pick("الأردنية").Email("sara@gmail.example");

        page.View.InvokeAsync(() => page.Rig.Language.SetLanguage(LanguageState.Arabic));

        Assert.Equal(["يجب أن ينتهي بريدك بـ @ju.example"], page.Problems);
        Assert.StartsWith("جامعتك شريكة", page.Notice);
        Assert.Equal("sara@gmail.example", page.View.Find("#s-email").GetAttribute("value"));
    }
}
