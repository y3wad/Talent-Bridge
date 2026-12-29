using System.Text.RegularExpressions;
using Bunit;
using frontend.Tests.Infrastructure;
using TalentBridge.Components.Layout;
using TalentBridge.Data;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>What the checks say about a challenge, in Arabic; the first passwords; and the Admin's sidebar (D113).</summary>
public partial class ReviewReasonsTests
{
    private static readonly string Sources = Parts().Replace(
        File.ReadAllText(Path.Combine(RazorText.Repository, "backend", "Challenges", "ChallengeRules.cs"))
        + File.ReadAllText(Path.Combine(RazorText.Repository, "ai", "text-service", "app", "tasks.py")), "{}");

    /// <summary>What the backend writes when the AI blocks without a reason.</summary>
    private const string WithoutReason = "Low-effort challenge";

    [GeneratedRegex(@"\{[^{}]+\}")]
    private static partial Regex Parts();

    // the texts that the rules and the AI add to their reasons
    [GeneratedRegex("""(?:reasons\.Add\(|reasons\.append\(|admin_notes\.append\(|\? )\$?f?"([^"]+)"|: \$"(Same text[^"]+)";""")]
    private static partial Regex Written();

    [Fact]
    public void Every_translated_reason_is_still_written_somewhere() =>
        Assert.All(ReviewReasons.Known.Except([WithoutReason]), reason => Assert.Contains('"' + Parts().Replace(reason, "{}") + '"', Sources));

    [Fact]
    public void The_text_without_a_reason_is_the_backends() =>
        Assert.Contains($"\"{WithoutReason}\"", File.ReadAllText(Path.Combine(RazorText.Repository, "backend", "Challenges", "ChallengeService.cs")));

    [Fact]
    public void Every_reason_that_is_written_has_an_arabic_text()
    {
        var known = ReviewReasons.Known.Select(r => Parts().Replace(r, "{}")).ToHashSet();
        var written = Written().Matches(Sources).Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value)
            .Where(text => text.Contains(' ')).ToList();

        Assert.True(written.Count >= 14, string.Join('\n', written));
        Assert.All(written, text => Assert.Contains(text, known));
    }

    [Fact]
    public void The_reasons_are_listed_one_by_one_and_an_admins_own_words_stay()
    {
        const string stored = "Description too short (at least 40 words); Same text in Goals and Evaluation criteria; اكتبوا كيف تُسلَّم الجائزة";

        Assert.Equal(["الوصف قصير جداً (أقله \u206840\u2069 كلمة)", "النص نفسه في: \u2068الغاية\u2069، \u2068معايير التقييم\u2069", "اكتبوا كيف تُسلَّم الجائزة"],
            ReviewReasons.Of(stored, english: false));
        Assert.Equal(3, ReviewReasons.Of(stored, english: true).Count);
        Assert.Empty(ReviewReasons.Of(null, english: false));
    }

    [Fact]
    public void A_first_password_is_easy_to_read_and_never_the_same()
    {
        var passwords = Enumerable.Range(0, 200).Select(_ => FirstPassword.Suggest()).ToList();

        Assert.Equal(200, passwords.Distinct().Count());
        Assert.All(passwords, p => Assert.Matches("^[a-hjkmnp-z2-9]{4}(-[a-hjkmnp-z2-9]{4}){3}$", p));
    }

    // ---------- the sidebar ----------

    [Fact]
    public void The_sidebar_counts_what_waits_and_searches_organizations()
    {
        using var rig = new AdminRig();
        rig.Answer("api/challenges", Samples.Page(rig.Sample.Waiting) with { Total = 3 });
        rig.Rig.AddDesignData();
        var layout = rig.Rig.Render<AdminLayout>();

        layout.WaitForAssertion(() => Assert.Equal("3", layout.Find(".side-nav a[href='admin/challenges'] .nav-count").TextContent));
        layout.Find(".topbar-search input").Change(" yarmouk ");
        layout.Find(".topbar-search").Submit();
        Assert.Equal("admin/organizations?search=yarmouk", rig.Address);
        layout.WaitForAssertion(() => Assert.Equal(2, rig.Calls("api/challenges").Count)); // counted again on the next page
    }

    [Fact]
    public void Another_account_never_asks_for_the_counts()
    {
        using var rig = new StudentRig();
        rig.Rig.AddDesignData();
        rig.Rig.Render<AdminLayout>();

        Assert.Empty(rig.Calls("api/challenges"));
    }
}
