using System.Net;
using Bunit;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using TalentBridge.Api;
using TalentBridge.Auth;
using TalentBridge.Components.Layout;
using TalentBridge.Components.Pages.Admin;
using TalentBridge.Components.Pages.Company;
using TalentBridge.Components.Pages.Evaluator;
using TalentBridge.Components.Pages.Student;
using TalentBridge.Components.Shared;
using TalentBridge.Data;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>Job offers (D119): a company sends them, students answer, the company or an Admin withdraws them.</summary>
public class JobOffersTests
{
    private const string Offers = JobOfferResponse.List, Received = ReceivedJobOfferResponse.List, TheSolution = "api/submissions/70";

    private static RepresentativeRig Company(string language = LanguageState.English)
    {
        var rig = new RepresentativeRig("rep@company.example", 9, language);
        AtCompany(rig.Rig);
        return rig.Answer(Offers, new[] { rig.Sample.Offer, rig.Sample.OldOffer }).Answer(TheSolution, rig.Sample.Win);
    }

    private static EvaluatorRig Evaluator(bool atCompany = true)
    {
        var rig = new EvaluatorRig();
        if (atCompany)
            AtCompany(rig.Rig);
        else
            rig.Rig.Client.Session.SetAccount(rig.Rig.Client.Session.Account! with { OrganizationType = OrganizationTypes.University });
        return rig.Answer(Offers, new[] { rig.Sample.Offer, rig.Sample.OldOffer }).Answer(TheSolution, rig.Sample.Win);
    }

    private static void AtCompany(FormRig rig) => rig.Client.Session.SetAccount(rig.Client.Session.Account! with { OrganizationType = OrganizationTypes.Company });

    private static IRenderedComponent<T> Listed<T>(IRenderedComponent<T> page, int count) where T : IComponent
    {
        page.WaitForAssertion(() => Assert.Equal(count, page.FindAll(".offer").Count));
        return page;
    }

    // ---------- the list ----------

    [Fact]
    public void A_company_sees_its_offers_with_every_answer()
    {
        using var rig = Company();
        var page = Listed(rig.Open<CompanyOffers>(), 2);

        Assert.Equal(["Data engineer", "Systems analyst"], page.FindAll(".offer h2").Select(h => Shown.Words(h.TextContent)));
        Assert.Equal(["Accepted", "No answer yet", "Declined"], page.FindAll(".offer .stage").Select(s => Shown.Words(s.TextContent)));
        Assert.Equal("company/solutions/70", page.Find(".offer .row-facts a").GetAttribute("href"));
        Assert.Contains("rep@company.example", page.Text(".offer"));
        Assert.Equal("company/new-offer", page.Find(".page-title a").GetAttribute("href"));
        Assert.DoesNotContain("The offer is sent", page.Text());
    }

    [Theory]
    [InlineData("company/offers?show=waiting", new[] { "Data engineer" })]
    [InlineData("company/offers?show=accepted", new[] { "Data engineer" })]
    [InlineData("company/offers?search=rana", new[] { "Systems analyst" })]
    [InlineData("company/offers?search=friend%40uni.example", new[] { "Data engineer" })]
    [InlineData("company/offers?search=analyst&page=7", new[] { "Systems analyst" })] // a page that does not exist: the last one
    [InlineData("company/offers?show=nonsense", new[] { "Data engineer", "Systems analyst" })]
    public void The_address_says_what_is_shown(string address, string[] titles)
    {
        using var rig = Company();
        var page = Listed(rig.OpenAt<CompanyOffers>(address), titles.Length);

        Assert.Equal(titles, page.FindAll(".offer h2").Select(h => Shown.Words(h.TextContent)));
    }

    [Fact]
    public void Nothing_found_and_no_offers_at_all_are_not_the_same()
    {
        using var rig = Company();
        var page = rig.OpenAt<CompanyOffers>("company/offers?search=nobody");
        page.WaitForAssertion(() => Assert.Contains("No offers here", page.Text()));

        using var empty = Company();
        var first = empty.Answer(Offers, Array.Empty<object>()).Open<CompanyOffers>();
        first.WaitForAssertion(() => Assert.Contains("No offers yet", first.Text()));
    }

    [Fact]
    public void The_search_goes_into_the_address_and_keeps_the_tab()
    {
        using var rig = Company();
        var page = Listed(rig.OpenAt<CompanyOffers>("company/offers?show=waiting"), 1);

        page.Find("#jo-search").Change(" data ");

        Assert.Equal("company/offers?show=waiting&search=data", rig.Address);
    }

    [Fact]
    public void Many_offers_come_in_pages()
    {
        using var rig = Company();
        rig.Answer(Offers, Enumerable.Range(1, 23).Select(n => rig.Sample.OldOffer with { Id = n, Title = $"Job {n}" }).ToArray());

        var page = Listed(rig.OpenAt<CompanyOffers>("company/offers?page=3"), 3);

        Assert.Contains("23 job offers", page.Text(".found"));
        Assert.Contains("Job 21", page.Text(".offer h2"));
    }

    [Fact]
    public void An_offer_that_was_just_sent_is_announced()
    {
        using var rig = Company();
        var page = Listed(rig.OpenAt<CompanyOffers>("company/offers?sent=51"), 2);

        Assert.Contains("The offer is sent.", page.Text("[role=status]"));
    }

    // ---------- deleted accounts (D130) ----------

    [Theory]
    [InlineData(LanguageState.English, "Deleted account")]
    [InlineData(LanguageState.Arabic, "حساب محذوف")]
    public void A_deleted_account_keeps_the_name_and_has_no_address(string language, string shown)
    {
        using var rig = Company(language);
        var offer = rig.Sample.Offer;
        rig.Answer(Offers, new[] { offer with { SentByEmail = Deleted, Recipients = [offer.Recipients[0] with { Email = Deleted }, offer.Recipients[1]] } });
        var page = Listed(rig.Open<CompanyOffers>(), 1);

        Assert.Contains(shown, page.Text(".offer .row-facts"));
        Assert.Equal([shown, offer.Recipients[1].Email], page.FindAll(".offer .person-who small").Select(s => Shown.Words(s.TextContent)));
        Assert.Contains(offer.Recipients[0].FullName, page.Text(".offer .person-who"));
        Assert.DoesNotContain("deleted.invalid", page.Markup);
    }

    [Fact]
    public void An_offer_cannot_go_to_a_deleted_account()
    {
        using var rig = Company();
        var members = rig.Sample.Win.Team.Members;
        rig.Answer(TheSolution, rig.Sample.Win with { Team = rig.Sample.Win.Team with { Members = [members[0] with { Email = Deleted }, .. members.Skip(1)] } })
            .Answer(Offers, rig.Sample.Offer);
        var page = rig.OpenAt<CompanyNewOffer>("company/new-offer?solution=70");
        page.WaitForAssertion(() => Assert.True(page.Has(".members input")));

        var boxes = page.FindAll(".members input");
        Assert.Equal((true, false), (boxes[0].HasAttribute("disabled"), boxes[0].HasAttribute("checked")));
        Assert.Contains("Deleted account", page.Text(".members label"));
        page.Find("#o-title").Change("Data engineer");
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.True(rig.Calls(Offers).Count > 0));
        Assert.DoesNotContain("deleted.invalid", rig.Calls(Offers)[0].Body);
        Assert.Contains(members[1].Email, rig.Calls(Offers)[0].Body);
    }

    [Fact]
    public void The_made_up_address_is_the_backends() =>
        Assert.Contains($"DeletedDomain = \"{PersonEmail.DeletedDomain}\";", File.ReadAllText(Path.Combine(RazorText.Repository, "backend", "Models", "Account.cs")));

    private const string Deleted = $"deleted-0123456789abcdef0123456789abcdef{PersonEmail.DeletedDomain}";

    // ---------- withdrawing ----------

    [Fact]
    public void A_representative_withdraws_an_offer_after_a_question()
    {
        using var rig = Company();
        var withdrawn = rig.Sample.Offer with { Recipients = [rig.Sample.Offer.Recipients[0], rig.Sample.Offer.Recipients[1] with { Status = JobOfferStatus.Withdrawn, RespondedAt = Samples.Now }] };
        rig.Answer($"{Offers}/51/withdraw", withdrawn);
        var page = Listed(rig.Open<CompanyOffers>(), 2);

        page.Button("Withdraw the offer").Click(); // only one of the two still waits
        Assert.Empty(rig.Calls($"{Offers}/51/withdraw"));
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Equal(["Accepted", "Withdrawn", "Declined"], page.FindAll(".offer .stage").Select(s => Shown.Words(s.TextContent))));
        Assert.False(page.HasButton("Withdraw the offer"));
    }

    [Fact]
    public void When_the_last_student_answered_meanwhile_the_card_shows_it()
    {
        using var rig = Company();
        rig.Refuse($"{Offers}/51/withdraw", HttpStatusCode.Conflict, "Every recipient has already answered; there is nothing to withdraw.")
            .Answer($"{Offers}/51", rig.Sample.Offer with { Recipients = rig.Sample.Offer.Recipients.Select(r => r with { Status = JobOfferStatus.Accepted, RespondedAt = Samples.Now }).ToList() });
        var page = Listed(rig.Open<CompanyOffers>(), 2);

        page.Button("Withdraw the offer").Click();
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Equal(["Accepted", "Accepted", "Declined"], page.FindAll(".offer .stage").Select(s => Shown.Words(s.TextContent))));
        Assert.Contains("there is nothing to withdraw", page.Text("[role=alert]"));
        Assert.False(page.HasButton("Withdraw the offer"));
    }

    [Fact]
    public void An_evaluator_sees_the_offers_and_sends_new_ones_but_withdraws_none()
    {
        using var rig = Evaluator();
        var page = Listed(rig.Open<EvaluatorOffers>(), 2);

        Assert.False(page.HasButton("Withdraw the offer"));
        Assert.Equal("evaluator/new-offer", page.Find(".page-title a").GetAttribute("href"));
        Assert.Equal("evaluator/solutions/70", page.Find(".offer .row-facts a").GetAttribute("href"));
    }

    [Fact]
    public void An_admin_sees_the_company_and_withdraws_but_sends_none()
    {
        using var rig = new AdminRig();
        rig.Answer(Offers, new[] { rig.Sample.Offer with { Company = new(12, "Blue Harbour") }, rig.Sample.OldOffer });
        var page = Listed(rig.OpenAt<AdminOffers>("admin/offers?search=harbour"), 1); // the name of a company is found too

        Assert.Equal(["admin/organizations/12", "admin/solutions/70"], page.FindAll(".offer .row-facts a").Select(a => a.GetAttribute("href")));
        Assert.True(page.HasButton("Withdraw the offer"));
        Assert.False(page.Has(".page-title a"));
    }

    [Fact]
    public void The_offers_of_a_company_are_not_for_the_evaluators_of_a_university()
    {
        using var rig = Evaluator(atCompany: false);

        var page = rig.Open<EvaluatorOffers>();

        Assert.False(page.Has(".page-title"));
        Assert.Empty(rig.Calls(Offers));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_menu_of_an_evaluator_has_offers_only_at_a_company(bool atCompany)
    {
        using var rig = Evaluator(atCompany);

        var layout = rig.Rig.Render<EvaluatorLayout>();

        Assert.Equal(atCompany, layout.Has("a[href='evaluator/offers']"));
    }

    // ---------- sending ----------

    [Fact]
    public void An_offer_to_the_winners_belongs_to_the_internship_and_goes_to_all()
    {
        using var rig = Company();
        rig.On(Offers, _ => FakeApi.Json(HttpStatusCode.Created, Samples.Json(rig.Sample.Offer)));
        var page = rig.OpenAt<CompanyNewOffer>("company/new-offer?solution=70");
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".tick input").Count));
        Assert.All(page.FindAll(".tick input"), box => Assert.True(box.HasAttribute("checked")));
        Assert.Contains("To the team The Pulse", page.Text(".page-title"));

        page.Find("#o-title").Change(" Data engineer ");
        page.Find("form.offer-form").Submit();

        page.WaitForAssertion(() => Assert.Equal("company/offers?sent=51", rig.Address));
        Assert.Equal("Data engineer", rig.Sent(Offers, "title"));
        Assert.Equal($"""["{Samples.Me}","{Samples.Friend}"]""", rig.Sent(Offers, "recipientEmails"));
        Assert.Equal(("70", "81"), (rig.Sent(Offers, "submissionId"), rig.Sent(Offers, "rewardId")));
    }

    [Fact]
    public void One_member_and_no_reward_can_be_chosen()
    {
        using var rig = Company();
        rig.On(Offers, _ => FakeApi.Json(HttpStatusCode.Created, Samples.Json(rig.Sample.Offer)));
        var page = rig.OpenAt<CompanyNewOffer>("company/new-offer?solution=70");
        page.WaitForAssertion(() => Assert.True(page.Has("#o-reward")));

        page.FindAll(".tick input")[0].Change(false);
        page.Find("#o-reward").Change("");
        page.Find("#o-title").Change("Data engineer");
        page.Find("form.offer-form").Submit();

        page.WaitForAssertion(() => Assert.Equal("company/offers?sent=51", rig.Address));
        Assert.Equal($"""["{Samples.Friend}"]""", rig.Sent(Offers, "recipientEmails"));
        Assert.Equal((null, null), (rig.Sent(Offers, "submissionId"), rig.Sent(Offers, "rewardId")));
    }

    [Fact]
    public void A_team_that_did_not_win_gets_an_offer_of_its_own()
    {
        using var rig = Company();
        rig.Answer(TheSolution, rig.Sample.Solution with { Status = SubmissionStatus.NotSelected }).On(Offers, _ => FakeApi.Json(HttpStatusCode.Created, Samples.Json(rig.Sample.OldOffer)));
        var page = rig.OpenAt<CompanyNewOffer>("company/new-offer?solution=70");
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".tick input").Count));
        Assert.False(page.Has("#o-reward"));

        page.Find("#o-title").Change("Data engineer");
        page.Find("form.offer-form").Submit();

        page.WaitForAssertion(() => Assert.Equal("company/offers?sent=50", rig.Address));
        Assert.Null(rig.Sent(Offers, "submissionId"));
    }

    [Fact]
    public void Without_a_member_or_a_title_nothing_is_sent()
    {
        using var rig = Company();
        var page = rig.OpenAt<CompanyNewOffer>("company/new-offer?solution=70");
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".tick input").Count));

        page.Find("#o-title").Change("   ");
        page.Find("form.offer-form").Submit();
        Assert.Equal("true", page.Find("#o-title").GetAttribute("aria-invalid"));

        page.Find("#o-title").Change("Data engineer");
        foreach (var index in new[] { 0, 1 })
            page.FindAll(".tick input")[index].Change(false);
        page.Find("form.offer-form").Submit();

        Assert.Contains("Choose at least one student.", page.Text(".field-problem"));
        Assert.Empty(rig.Calls(Offers));
    }

    [Fact]
    public void Addresses_are_typed_or_pasted_and_checked()
    {
        using var rig = Company();
        rig.On(Offers, _ => FakeApi.Json(HttpStatusCode.Created, Samples.Json(rig.Sample.OldOffer)));
        var page = rig.Open<CompanyNewOffer>();
        page.Find("#o-title").Change("Data engineer");

        page.Find("#o-emails").Change("rana@uni.example, not-an-address");
        page.Find("form.offer-form").Submit();
        Assert.Contains("Not an email address: not-an-address", page.Text(".field-problem"));
        Assert.Empty(rig.Calls(Offers));

        page.Find("#o-emails").Change("rana@uni.example\nRANA@uni.example\n s@uni.example ");
        page.Find("form.offer-form").Submit();

        page.WaitForAssertion(() => Assert.Equal("company/offers?sent=50", rig.Address));
        Assert.Equal("""["rana@uni.example","s@uni.example"]""", rig.Sent(Offers, "recipientEmails"));
    }

    [Fact]
    public void A_student_who_is_not_there_is_named_and_what_was_typed_stays()
    {
        using var rig = Company(LanguageState.Arabic);
        rig.Refuse(Offers, HttpStatusCode.NotFound, "No student with these emails: nobody@uni.example.");
        var page = rig.Open<CompanyNewOffer>();
        page.Find("#o-title").Change("مهندس");
        page.Find("#o-emails").Change("nobody@uni.example");

        page.Find("form.offer-form").Submit();

        page.WaitForAssertion(() => Assert.Contains("لا طالب بهذا البريد: nobody@uni.example.", page.Text("[role=alert]")));
        Assert.Equal("مهندس", page.Find("#o-title").GetAttribute("value"));
        Assert.Empty(rig.Address); // still on the form
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Forbidden)]
    public void A_solution_of_another_organization_is_not_found(HttpStatusCode status)
    {
        using var rig = Company();
        rig.Refuse(TheSolution, status, "Submission not found.");

        var page = rig.OpenAt<CompanyNewOffer>("company/new-offer?solution=70");

        page.WaitForAssertion(() => Assert.Contains("This solution was not found", page.Text()));
        Assert.False(page.Has("form.offer-form"));
        Assert.EndsWith("/company/new-offer", page.Find(".empty-box a").GetAttribute("href"));
    }

    [Theory]
    [InlineData(null, 0, 0)]
    [InlineData("a@b.example", 1, 0)]
    [InlineData("a@b.example;c@d.example،e@f.example؛g@h.example", 4, 0)]
    [InlineData("a@b.example\r\n\r\nA@B.example", 1, 0)]
    [InlineData("Sara <a@b.example>", 1, 1)]
    [InlineData("a@b @b.example a@b. a@@b.example", 0, 4)]
    public void A_list_of_addresses_is_read(string? text, int good, int wrong)
    {
        var (emails, rest) = EmailList.Read(text);

        Assert.Equal((good, wrong), (emails.Count, rest.Count));
    }

    [Theory]
    [InlineData(SubmissionStatus.Winner, true)]
    [InlineData(SubmissionStatus.NotSelected, true)]
    [InlineData(SubmissionStatus.Rejected, false)]
    [InlineData(SubmissionStatus.Evaluated, false)]
    public void The_page_of_a_solution_leads_to_an_offer_once_it_has_a_result(SubmissionStatus status, bool offered)
    {
        const string link = "a[href$='/new-offer?solution=70']";
        using var company = Company();
        company.Answer(TheSolution, company.Sample.Solution with { Status = status }).Answer($"{TheSolution}/evaluations", Array.Empty<object>());
        var page = company.Open<CompanySolution>(70);
        page.WaitForAssertion(() => Assert.True(page.Has(".review-head")));
        Assert.Equal(offered, page.Has(link));

        using var university = Evaluator(atCompany: false);
        university.Answer(TheSolution, university.Sample.Solution with { Status = status }).Answer($"{TheSolution}/evaluations", Array.Empty<object>());
        var other = university.Open<EvaluatorSolution>(70);
        other.WaitForAssertion(() => Assert.True(other.Has(".review-head")));
        Assert.False(other.Has(link));
    }

    // ---------- the student ----------

    [Fact]
    public void A_student_accepts_after_a_question_and_sees_what_comes_next()
    {
        using var rig = new StudentRig();
        rig.Answer(Received, new[] { rig.Sample.Received }).Answer($"{Offers}/51/response", rig.Sample.Received with { Status = JobOfferStatus.Accepted, RespondedAt = Samples.Now });
        var page = rig.Open<Offers>();
        page.WaitForAssertion(() => Assert.Contains("Data engineer", page.Text(".panel")));
        Assert.Contains("With your win in the challenge Predict pump failures", page.Text(".panel"));

        page.Button("Accept").Click();
        Assert.Empty(rig.Calls($"{Offers}/51/response"));
        Assert.True(page.Has(".confirm-yes.good")); // nothing is lost by accepting, so it is not red
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Contains("You accepted", page.Text(".panel")));
        Assert.Equal("True", rig.Sent($"{Offers}/51/response", "accept"));
        Assert.DoesNotContain("Waiting for your answer", page.Text());
        Assert.False(page.HasButton("Decline"));
    }

    [Fact]
    public void A_student_declines()
    {
        using var rig = new StudentRig();
        rig.Answer(Received, new[] { rig.Sample.Received }).Answer($"{Offers}/51/response", rig.Sample.Received with { Status = JobOfferStatus.Declined, RespondedAt = Samples.Now });
        var page = rig.Open<Offers>();
        page.WaitForAssertion(() => Assert.True(page.HasButton("Decline")));

        page.Button("Decline").Click();
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Contains("You declined", page.Text(".panel")));
        Assert.Equal("False", rig.Sent($"{Offers}/51/response", "accept"));
    }

    [Fact]
    public void An_offer_that_was_withdrawn_meanwhile_says_so()
    {
        using var rig = new StudentRig();
        var withdrawn = false;
        rig.On(Received, _ => FakeApi.Json(HttpStatusCode.OK, Samples.Json(new[] { rig.Sample.Received with { Status = withdrawn ? JobOfferStatus.Withdrawn : JobOfferStatus.Pending } })))
            .On($"{Offers}/51/response", _ => { withdrawn = true; return FakeApi.Problem(HttpStatusCode.Conflict, "This offer has already been answered or withdrawn."); });
        var page = rig.Open<Offers>();
        page.WaitForAssertion(() => Assert.True(page.HasButton("Accept")));

        page.Button("Accept").Click();
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Contains("The offer was withdrawn", page.Text(".panel")));
        Assert.False(page.HasButton("Accept"));
    }

    [Fact]
    public void The_home_page_shows_offers_that_wait_and_then_the_answer()
    {
        using var rig = new StudentRig();
        rig.Answer(Received, new[] { rig.Sample.Received, rig.Sample.Received with { Id = 40, Title = "An old one", Status = JobOfferStatus.Declined, RespondedAt = Samples.Now } })
            .Answer($"{Offers}/51/response", rig.Sample.Received with { Status = JobOfferStatus.Accepted, RespondedAt = Samples.Now });
        var page = rig.Open<Dashboard>();
        page.WaitForAssertion(() => Assert.Contains("Job offers for you", page.Text()));
        Assert.DoesNotContain("An old one", page.Text());

        page.Button("Accept").Click();
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Contains("You accepted", page.Text()));
    }

    [Fact]
    public void Without_offers_the_home_page_has_no_box_and_the_page_says_so()
    {
        using var rig = new StudentRig();
        var home = rig.Open<Dashboard>();
        home.WaitForAssertion(() => Assert.True(home.Has(".dash-grid .empty-box")));
        Assert.DoesNotContain("Job offers for you", home.Text());

        var page = rig.Open<Offers>();
        page.WaitForAssertion(() => Assert.Contains("No offers yet", page.Text()));
    }

    // ---------- both languages ----------

    [Theory]
    [InlineData(LanguageState.Arabic)]
    [InlineData(LanguageState.English)]
    public void Nothing_on_the_pages_is_in_the_other_language(string language)
    {
        var texts = new List<string>();
        void Read<T>(IRenderedComponent<T> page) where T : IComponent => texts.AddRange(PageRig.Texts(page.Markup));

        using (var rig = Company(language))
        {
            var withdrawn = rig.Sample.OldOffer with { Id = 49, Recipients = [rig.Sample.OldOffer.Recipients[0] with { Status = JobOfferStatus.Withdrawn }] };
            rig.Answer(Offers, new[] { rig.Sample.Offer, rig.Sample.OldOffer, withdrawn });
            var list = Listed(rig.OpenAt<CompanyOffers>("company/offers?sent=51"), 3);
            list.Button(rig.Sample.T("سحب العرض", "Withdraw the offer")).Click();
            Read(list);
            Read(rig.Answer(Offers, Array.Empty<object>()).Open<CompanyOffers>());

            var team = rig.OpenAt<CompanyNewOffer>("company/new-offer?solution=70");
            team.WaitForAssertion(() => Assert.True(team.Has("#o-reward")));
            foreach (var index in new[] { 0, 1 })
                team.FindAll(".tick input")[index].Change(false);
            team.Find("form.offer-form").Submit();
            Read(team);
            rig.Nav.NavigateTo("company/new-offer");
            var byEmail = rig.Open<CompanyNewOffer>();
            byEmail.Find("form.offer-form").Submit();
            Read(byEmail);
        }
        using (var rig = new StudentRig(language))
        {
            rig.Answer(Received, Enum.GetValues<JobOfferStatus>().Select((status, i) => rig.Sample.Received with { Id = i + 1, Status = status, RespondedAt = status == JobOfferStatus.Pending ? null : Samples.Now }).ToArray());
            var page = rig.Open<Offers>();
            page.WaitForAssertion(() => Assert.Equal(4, page.FindAll(".invitation").Count));
            Read(page);
            page.Button(rig.Sample.T("قبول", "Accept")).Click();
            Read(page);
            Read(rig.Answer(Received, Array.Empty<object>()).Open<Offers>());
        }

        var english = language == LanguageState.English;
        var wrong = texts.Where(t => english ? RazorText.HasArabic(t) : t.Any(char.IsAsciiLetter) && !RazorText.HasArabic(t)
            && !t.Contains('@') && t is not "TalentBridge").Distinct().ToList();
        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
    }
}
