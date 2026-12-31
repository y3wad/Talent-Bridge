using System.Text.RegularExpressions;
using AngleSharp.Dom;
using Bunit;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using TalentBridge.Components.Layout;
using TalentBridge.Components.Pages;
using TalentBridge.Components.Pages.Student;
using TalentBridge.Components.Shared;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>The privacy policy and the terms (D126): marked as drafts, linked, and in line with what the site really does.</summary>
public partial class LegalPagesTests
{
    private static string Source(params string[] path) => File.ReadAllText(Path.Combine([RazorText.Repository, .. path]));

    private static string TextOf<T>(FormRig rig) where T : IComponent => Spaces().Replace(
        string.Join(' ', rig.Render<T>().Find("main").Descendants<IText>().Select(t => t.Data)), " ");

    [Theory]
    [InlineData(LanguageState.English, "A draft for legal review, not in force yet", "31 December 2026", "To be added: the contact address")]
    [InlineData(LanguageState.Arabic, "مسودة للمراجعة القانونية، ولم تصبح سارية بعد", "31 كانون الأول 2026", "يُستكمل: عنوان التواصل")]
    public void Both_are_marked_as_drafts_and_name_what_is_missing(string language, string draft, string date, string missing)
    {
        using var rig = new FormRig(language);

        Assert.All(new[] { TextOf<Privacy>(rig), TextOf<Terms>(rig) }, text =>
        {
            Assert.Contains(draft, text);
            Assert.Contains(date, text);
            Assert.Contains(missing, text);
        });
    }

    [Fact]
    public void The_contact_address_comes_from_the_settings()
    {
        using var rig = new FormRig(LanguageState.English);
        rig.Services.Configure<ContactOptions>(o => o.Email = "privacy@talentbridge.example");

        var page = rig.Render<Privacy>();

        Assert.Equal(2, page.FindAll("a[href='mailto:privacy@talentbridge.example']").Count);
        Assert.DoesNotContain("the contact address", page.Markup);
    }

    [Fact]
    public void The_site_comes_with_the_address_of_the_support() =>
        Assert.Matches("\"Contact\": \\{\\s+\"Email\": \"support@talentbridge\\.company\"", Source("4. frontend", "appsettings.json"));

    [Fact]
    public void The_footer_and_the_settings_link_to_both()
    {
        using var rig = new FormRig(LanguageState.English);

        foreach (var page in new[] { rig.Render<PublicLayout>().Find(".footer"), rig.Render<AccountSettings>(p => p.Add(s => s.Address, "settings")).Find(".legal-note") })
            Assert.Equal(["privacy", "terms"], page.QuerySelectorAll("a[href='privacy'], a[href='terms']").Select(a => a.GetAttribute("href")!));
        Assert.Equal(4, rig.Render<PublicLayout>().FindAll(".footer .socials a").Count); // they stay (the user's wish)
    }

    /// <summary>In a new tab: leaving the registration would lose the password and the picture.</summary>
    [Theory]
    [InlineData("register")]
    [InlineData("apply")]
    public void The_registration_links_to_both_in_a_new_tab(string address)
    {
        using var rig = new FormRig(LanguageState.English);
        rig.Services.GetRequiredService<NavigationManager>().NavigateTo(address);

        var page = rig.Render<Register>();
        page.WaitForElement(".legal-note");

        var links = page.FindAll(".legal-note a");
        Assert.Equal(["privacy", "terms"], links.Select(a => a.GetAttribute("href")!));
        Assert.All(links, a => Assert.Equal(("_blank", "noopener"), (a.GetAttribute("target"), a.GetAttribute("rel"))));
    }

    [Fact]
    public void The_terms_lead_to_the_part_about_deletion()
    {
        using var rig = new FormRig(LanguageState.English);
        Assert.NotNull(rig.Render<Terms>().Find("a[href='privacy#deletion']"));

        Assert.Equal("Correction and deletion", rig.Render<Privacy>().Find("#deletion").TextContent);
        Assert.Contains(rig.JSInterop.Invocations, call => call.Identifier == "tb.showPart"); // the browser alone does not scroll there
    }

    // ---------- archived and deleted accounts (D130) ----------

    [Fact]
    public void The_policy_says_what_archiving_and_deleting_mean()
    {
        using var rig = new FormRig(LanguageState.English);
        var text = TextOf<Privacy>(rig);

        Assert.All([
            "We then delete your account permanently, with what is yours alone: your email address, profile, photo, background, skills, notifications, sign-ins and the application with a university ID. This cannot be undone.",
            "What also belongs to others stays, with your name and that of your university or organization",
            "What was deleted is gone from the backups 14 days later.",
            "Our team can archive an account instead of deleting it",
            "Its owner cannot sign in, and lists no longer show it. Everything in it stays",
            "The picture is deleted 30 days after the decision, also when your account is archived",
        ], sentence => Assert.Contains(sentence, text));
        Assert.DoesNotContain("without your name", text);
        Assert.Contains("We delete an account permanently only when its owner asks for it.", TextOf<Terms>(rig));
    }

    // ---------- what they say is what the site does ----------

    public static TheoryData<string, string, string> Times() => new()
    {
        // where the time is set, what it reads, and the sentence of the policy
        { "backend/appsettings.json", "\"RetentionDays\": (\\d+)", "The picture is deleted {0} days after the decision" },
        { "backend/appsettings.json", "\"KeepDays\": (\\d+)", "Notifications What happened on the platform and concerns you, such as an invitation to a team. Why To tell you about it on the site. For how long {0} days." },
        { "backend/Auth/JwtOptions.cs", "RefreshTokenDays .*= (\\d+)", "A sign-in ends after {0} days without use" },
        { "backend/Auth/RefreshTokenCleanup.cs", "KeptAfterExpiry = TimeSpan.FromDays\\((\\d+)\\)", "its fingerprint is deleted {0} days later" },
        { "backend/Auth/TwoFactorReset.cs", "Keep = TimeSpan.FromDays\\((\\d+)\\)", "turn two-step verification off: {0} days after it ended" },
        { "backend/Email/OutgoingEmails.cs", "Window = TimeSpan.FromHours\\((\\d+)\\)", "Codes: {0} hours" },
        { "backend/Email/OutgoingEmails.cs", "WaitsAtMost = TimeSpan.FromDays\\((\\d+)\\)", "Until it is sent, {0} days at most, and then for 24 hours" },
        { "deploy/backup.sh", "keeps (\\d+) days", "Backups An encrypted copy of everything above, except the technical logs. Why To bring the site back after a failure. For how long {0} days" },
    };

    [Theory]
    [MemberData(nameof(Times))]
    public void The_times_are_those_of_the_site(string file, string pattern, string sentence)
    {
        var found = Regex.Match(Source(file.Split('/')), pattern);
        Assert.True(found.Success, $"{file} no longer sets the time as it did.");

        using var rig = new FormRig(LanguageState.English);
        Assert.Contains(string.Format(sentence, found.Groups[1].Value), TextOf<Privacy>(rig));
    }

    /// <summary>
    /// Under which heading of the policy each table is. A new table fails here: say in the policy what it keeps about people,
    /// for how long, and who sees it, then add it.
    /// </summary>
    private static readonly Dictionary<string, string> Tables = new()
    {
        ["Accounts"] = "Your account", ["Admins"] = "Your profile", ["Students"] = "Your profile", ["StudentSkills"] = "Your profile",
        ["Representatives"] = "Your profile", ["Evaluators"] = "Your profile", ["AccountPictures"] = "Photo and background",
        ["StudentVerifications"] = "Application with a university ID",
        ["Teams"] = "Teams, solutions and job offers", ["TeamMembers"] = "Teams, solutions and job offers", ["TeamInvitations"] = "Teams, solutions and job offers",
        ["Submissions"] = "Teams, solutions and job offers", ["SubmissionMembers"] = "Teams, solutions and job offers", ["Evaluations"] = "Teams, solutions and job offers",
        ["Rewards"] = "Teams, solutions and job offers", ["JobOffers"] = "Teams, solutions and job offers", ["JobOfferRecipients"] = "Teams, solutions and job offers",
        ["Challenges"] = "Challenges, conversations and requests", ["Collaborations"] = "Challenges, conversations and requests", ["SupportThreads"] = "Challenges, conversations and requests",
        ["SupportMessages"] = "Challenges, conversations and requests", ["MajorTransfers"] = "Challenges, conversations and requests",
        ["Notifications"] = "Notifications", ["OutgoingEmails"] = "Emails",
        ["RefreshTokens"] = "Security", ["EmailConfirmations"] = "Security", ["TwoFactorRecoveryCodes"] = "Security", ["TwoFactorEvents"] = "Security", ["TwoFactorResets"] = "Security",
        // Nothing about people:
        ["Organizations"] = "", ["Colleges"] = "", ["Majors"] = "", ["Skills"] = "", ["Categories"] = "", ["ChallengeCategories"] = "", ["ChallengeSkills"] = "",
    };

    [Fact]
    public void Every_table_of_the_database_is_covered()
    {
        var tables = Regex.Matches(Source("backend", "Data", "AppDbContext.cs"), "public DbSet<\\w+> (\\w+)").Select(m => m.Groups[1].Value).Order();
        Assert.Equal(tables, Tables.Keys.Order());

        using var rig = new FormRig(LanguageState.English);
        var headings = rig.Render<Privacy>().FindAll(".stored-data h3").Select(h => h.TextContent.Trim()).ToArray();
        Assert.Empty(Tables.Values.Where(v => v.Length > 0).Except(headings));
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
