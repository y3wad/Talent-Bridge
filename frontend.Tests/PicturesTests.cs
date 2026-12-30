using System.Net;
using Bunit;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using TalentBridge.Api;
using TalentBridge.Components.Layout;
using TalentBridge.Components.Pages;
using TalentBridge.Components.Pages.Admin;
using TalentBridge.Components.Pages.Company;
using TalentBridge.Components.Pages.Evaluator;
using TalentBridge.Components.Pages.Student;
using TalentBridge.Components.Shared;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>Photos and backgrounds of accounts (D124): the profile page of every role, the places that show a person, and the Admins' button.</summary>
public class PicturesTests
{
    private const string Own = AccountPicturesResponse.Own, Ticket = "0a1b.500000.sig", Cover = "9f8e.500000.sig";
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private static readonly string Shown1 = "data:image/webp;base64," + Convert.ToBase64String("one"u8);

    private static HttpResponseMessage File(string content)
    {
        var file = new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(content));
        file.Headers.ContentType = new("image/webp");
        return new(HttpStatusCode.OK) { Content = file };
    }

    private static TRig With<TRig>(TRig rig, string? photo = Ticket, string? background = null) where TRig : SignedInRig<TRig> =>
        rig.Answer(Own, new AccountPicturesResponse(photo, background)).On($"api/pictures/{Ticket}", _ => File("one")).On($"api/pictures/{Cover}", _ => File("cover"));

    private static IRenderedComponent<MyPictures> Panel(StudentRig rig)
    {
        var panel = rig.Rig.Render<MyPictures>();
        panel.WaitForAssertion(() => Assert.Single(rig.Calls(Own)));
        return panel;
    }

    private static void Choose<T>(IRenderedComponent<T> page, PictureKind kind, byte[] content, string type = "image/png") where T : class, IComponent =>
        page.FindComponents<InputFile>()[(int)kind].UploadFiles(InputFileContent.CreateFromBinary(content, "me.png", null, type));

    // ---------- the profile page ----------

    [Fact]
    public void Without_a_photo_there_are_initials_and_with_one_the_photo_is_in_the_menu_and_on_the_profile()
    {
        using var rig = With(new StudentRig(), photo: null);
        var menu = rig.Rig.Render<AppLayout>();
        var panel = Panel(rig);
        Assert.Equal("S\u200CA", menu.Text(".user-avatar"));
        Assert.Equal(2, panel.FindAll("input[type=file]").Count);
        Assert.False(panel.HasButton("Remove"));

        rig.Answer($"{Own}/Photo", new AccountPicturesResponse(Ticket, null));
        Choose(panel, PictureKind.Photo, Png);

        menu.WaitForAssertion(() => Assert.Equal(Shown1, menu.Find(".user-avatar img").GetAttribute("src")));
        var sent = Assert.Single(rig.Calls($"{Own}/Photo"));
        Assert.Equal(HttpMethod.Put, sent.Method);
        Assert.Equal(Png, sent.Form["Picture"].Bytes);
        Assert.Equal(("image/png", "picture"), (sent.Form["Picture"].Type, sent.Form["Picture"].FileName)); // never the file's own name
        Assert.Equal("", menu.Find(".user-avatar img").GetAttribute("alt")); // the name stands beside it
        panel.WaitForAssertion(() => Assert.Contains("Replace it", panel.Text(".my-pictures")));
        Assert.Equal("Replace: Photo", panel.FindAll("input[type=file]")[0].GetAttribute("aria-label"));
        Assert.Single(rig.Calls(Own)); // the menu and the profile share one answer
    }

    [Fact]
    public void A_picture_is_removed_after_a_question()
    {
        using var rig = With(new StudentRig(), background: Cover);
        var panel = Panel(rig);
        rig.Answer($"{Own}/Background", new AccountPicturesResponse(Ticket, null));

        panel.WaitForAssertion(() => Assert.Equal(2, panel.FindAll(".mini-btn.danger").Count));
        panel.FindAll(".mini-btn.danger")[1].Click();
        Assert.Contains("Remove this picture?", panel.Text(".my-pictures"));
        Assert.Empty(rig.Calls($"{Own}/Background"));
        panel.FindAll("button").Last(b => Shown.Words(b.TextContent) == "Remove").Click();

        panel.WaitForAssertion(() => Assert.Equal(HttpMethod.Delete, Assert.Single(rig.Calls($"{Own}/Background")).Method));
        panel.WaitForAssertion(() => Assert.Single(panel.FindAll(".mini-btn.danger")));
    }

    [Theory]
    [InlineData("%PDF-1.7", "image/png", "Choose a JPEG, PNG or WebP picture.")]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg'/>", "image/svg+xml", "Choose a JPEG, PNG or WebP picture.")]
    [InlineData(null, "image/png", "The picture is larger than 5 MB. Choose a smaller one.")]
    public void A_file_that_the_API_would_refuse_is_not_sent(string? content, string type, string message)
    {
        using var rig = With(new StudentRig(), photo: null);
        var panel = Panel(rig);

        Choose(panel, PictureKind.Photo, content is null ? new byte[5 * 1024 * 1024 + 1] : System.Text.Encoding.UTF8.GetBytes(content), type);

        panel.WaitForAssertion(() => Assert.Contains(message, panel.Text("[role=alert]")));
        Assert.Empty(rig.Calls($"{Own}/Photo"));
    }

    [Theory]
    [InlineData(LanguageState.English, "The picture is too small. Each side must have at least 96 pixels.")]
    [InlineData(LanguageState.Arabic, "الصورة صغيرة جداً. يجب ألا يقل كل ضلع عن 96 بكسل.")]
    public void A_refusal_of_the_API_is_said_in_the_visitors_language(string language, string says)
    {
        using var rig = With(new StudentRig(language), photo: null).Refuse($"{Own}/Photo", HttpStatusCode.BadRequest, "The picture is too small. Each side must have at least 96 pixels.");
        var panel = Panel(rig);

        Choose(panel, PictureKind.Photo, Png);

        panel.WaitForAssertion(() => Assert.Contains(says, panel.Text(".my-pictures")));
        Assert.All(panel.FindAll("input[type=file]"), field => Assert.False(field.HasAttribute("disabled"))); // another one can be chosen
    }

    [Fact]
    public void Every_role_changes_its_pictures_on_its_profile_page()
    {
        static void Look<TRig, TPage>(TRig rig, bool organization) where TRig : SignedInRig<TRig> where TPage : IComponent
        {
            using (With(rig, background: Cover))
            {
                var page = rig.Open<TPage>();
                page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("#pictures input[type=file]").Count));
                // An organization's page has the organization at the top, and the representative's own card below
                page.WaitForAssertion(() => Assert.Equal(Shown1, page.Find(organization ? ".my-card img.photo" : ".profile-head img.photo").GetAttribute("src")));
                Assert.Equal(!organization, page.Has(".profile-head img"));
                Assert.True(page.Has(organization ? ".my-card .my-cover img" : ".profile-head .cover img"));
                Assert.All(rig.Calls($"api/pictures/{Ticket}"), call => Assert.Equal("?size=Large", call.Query));
            }
        }
        Look<StudentRig, Profile>(new StudentRig().Answer(StudentProfileResponse.Path, Samples.Profile()), false);
        Look<CompanyRig, CompanyProfile>(new(), true);
        Look<UniversityRig, TalentBridge.Components.Pages.University.UniversityProfile>(new(), true);
        Look<EvaluatorRig, EvaluatorProfile>(new EvaluatorRig().Answer("api/challenges", Samples.Page()), false);
        Look<AdminRig, AdminProfile>(new AdminRig().Answer("api/admin/staff", new Samples(LanguageState.English).Staff).Answer(ThreadSummaryResponse.List, Array.Empty<object>()), false);
    }

    // ---------- where people are shown ----------

    [Fact]
    public async Task One_picture_is_read_once_and_only_for_the_account_that_may_see_it()
    {
        using var rig = With(new StudentRig());
        var photos = rig.Rig.Services.GetRequiredService<Photos>();

        Assert.All(await Task.WhenAll(photos.GetAsync(Ticket), photos.GetAsync(Ticket)), image => Assert.Equal(Shown1, image));
        Assert.Equal(Shown1, await photos.GetAsync("0a1b.500001.other")); // an hour later: another ticket, the same picture
        Assert.Single(rig.Rig.Api.Seen, s => s.Path.StartsWith("api/pictures/"));

        await rig.Rig.Client.SignInAsync(email: "other@uni.example");
        Assert.Null(await photos.GetAsync("0a1b.500001.other")); // the next account asks for itself
    }

    [Fact]
    public async Task A_photo_that_is_gone_leaves_the_initials_and_is_asked_for_again()
    {
        using var rig = new StudentRig().Refuse($"api/pictures/{Ticket}", HttpStatusCode.NotFound, "Picture not found.");
        var photo = rig.Rig.Render<Photo>(p => p.Add(x => x.Ticket, Ticket).Add(x => x.Name, "Sara Ahmad"));
        photo.WaitForAssertion(() => Assert.Single(rig.Calls($"api/pictures/{Ticket}")));
        Assert.Equal("S\u200CA", photo.Markup.Trim());

        rig.On($"api/pictures/{Ticket}", _ => File("one"));
        Assert.Equal(Shown1, await rig.Rig.Services.GetRequiredService<Photos>().GetAsync(Ticket));
    }

    /// <summary>No request names an address outside the API: a ticket from an answer is only ever a part of the path.</summary>
    [Fact]
    public void A_new_photo_takes_the_place_of_the_old_one_and_no_ticket_the_initials()
    {
        using var rig = With(new StudentRig());
        var photo = rig.Rig.Render<Photo>(p => p.Add(x => x.Ticket, Ticket).Add(x => x.Name, "Sara Ahmad"));
        photo.WaitForAssertion(() => Assert.Equal(Shown1, photo.Find("img").GetAttribute("src")));

        photo.Render(p => p.Add(x => x.Ticket, Cover));
        photo.WaitForAssertion(() => Assert.NotEqual(Shown1, photo.Find("img").GetAttribute("src")));
        photo.Render(p => p.Add(x => x.Ticket, null));
        photo.WaitForAssertion(() => Assert.False(photo.Has("img")));
    }

    // ---------- an Admin ----------

    [Fact]
    public void An_admin_sees_and_removes_the_pictures_of_an_account()
    {
        const string Who = "sara@uni.example", Address = "api/admin/accounts/sara%40uni.example/pictures";
        AccountSummaryResponse One(string? photo, bool has) => new(Who, "Student", "Sara Ahmad", null, true, false, Samples.Now, null, has, photo);
        using var rig = With(new AdminRig());
        var left = One(Ticket, true);
        rig.On("api/admin/accounts", _ => FakeApi.Json(HttpStatusCode.OK, Samples.Json(new PagedResponse<AccountSummaryResponse>([left], 1, 1, 50))))
            .Answer(Address, new AccountPicturesResponse(Ticket, Cover)).Answer($"{Address}/Photo", new AccountPicturesResponse(null, Cover));
        var page = rig.Open<AdminUsers>();
        page.WaitForAssertion(() => Assert.Equal(Shown1, page.Find(".person img.photo").GetAttribute("src")));
        Assert.Empty(rig.Calls(Address)); // read only when they are opened

        page.Button("Photo and background").Click();
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".account-pictures li").Count));
        left = One(null, true);
        page.Find(".account-pictures .danger").Click();
        Assert.Contains("Its owner gets a notification.", page.Text());
        page.FindAll(".account-pictures button").First(b => Shown.Words(b.TextContent) == "Remove").Click();

        page.WaitForAssertion(() => Assert.Equal(HttpMethod.Delete, Assert.Single(rig.Calls($"{Address}/Photo")).Method));
        page.WaitForAssertion(() => Assert.Single(page.FindAll(".account-pictures li")));
        page.WaitForAssertion(() => Assert.False(page.Has(".person .tile.big img, .person > .tile img")));
    }

    [Fact]
    public void An_account_without_pictures_has_no_button_for_them()
    {
        using var rig = new AdminRig();
        rig.Answer("api/admin/accounts", new PagedResponse<AccountSummaryResponse>([new("a@uni.example", "Student", "Sara Ahmad", null, true, false, Samples.Now, null)], 1, 1, 50));
        var page = rig.Open<AdminUsers>();

        page.WaitForAssertion(() => Assert.True(page.Has(".person")));
        Assert.False(page.HasButton("Photo and background"));
    }
}
