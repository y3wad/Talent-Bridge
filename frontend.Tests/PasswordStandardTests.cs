using System.Text.RegularExpressions;
using Bunit;
using frontend.Tests.Infrastructure;
using TalentBridge.Api;
using TalentBridge.Components.Shared;
using TalentBridge.Data;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>The password standard (D129): the same here as in the backend, and the field that ticks its rules off.</summary>
public class PasswordStandardTests
{
    private static string PathOf(params string[] path) => Path.Combine([RazorText.Repository, .. path]);

    // ---------- the same rules on both sides ----------

    [Fact]
    public void The_website_has_the_same_rules_and_the_same_list_as_the_backend()
    {
        static string WithoutNamespace(string file) => Regex.Replace(File.ReadAllText(file), "(?m)^namespace .*$", "").Replace("\r\n", "\n");

        Assert.Equal(WithoutNamespace(PathOf("backend", "Auth", "PasswordStandard.cs")), WithoutNamespace(PathOf("4. frontend", "Data", "PasswordStandard.cs")));
        Assert.Equal(File.ReadAllBytes(PathOf("backend", "Auth", "common-passwords.gz")), File.ReadAllBytes(PathOf("4. frontend", "Data", "common-passwords.gz")));
        Assert.True(PasswordStandard.IsCommon("Password2026!")); // the list is in the program
        Assert.False(PasswordStandard.IsCommon("Zebra-Lamp-93"));
    }

    [Fact]
    public void Every_answer_of_the_backend_has_its_texts()
    {
        var answers = Regex.Matches(File.ReadAllText(PathOf("backend", "Auth", "NewPassword.cs")), "\"(The [^\"]+\\.)\"").Select(m => m.Groups[1].Value).ToList();

        Assert.Equal(Enum.GetValues<PasswordRule>().Length, answers.Count);
        Assert.All(answers, answer =>
        {
            Assert.True(RazorText.HasArabic(FieldErrors.InPlainWords(answer, english: false) ?? ""), answer);
            Assert.NotEqual(answer, FieldErrors.InPlainWords(answer, english: true) ?? answer);
        });
    }

    // ---------- the field ----------

    private static string[] Lines(IRenderedComponent<NewPasswordInput> field, string state) =>
        [.. field.FindAll($".password-rules li.{state} > span").Select(s => s.ChildNodes[0].TextContent)];

    [Fact]
    public void A_rule_gets_its_tick_while_somebody_types()
    {
        using var rig = new FormRig(LanguageState.English);
        string? value = null;
        var field = rig.Render<NewPasswordInput>(p => p.Add(f => f.Id, "p").Add(f => f.Email, "lina@uni.example").Add(f => f.Name, "Lina Haddad").Bind(f => f.Value, value, v => value = v));
        void Type(string text) => field.Find("input").Input(text);

        Assert.Equal(7, field.FindAll(".password-rules li").Count);
        Assert.Empty(Lines(field, "met"));
        Assert.Empty(Lines(field, "wrong"));

        Type("z");
        Assert.Equal(["A small letter (a–z)", "The letters must be English", "Without your name or email"], Lines(field, "met"));
        Type("zeB4");
        Assert.Equal(["A capital letter (A–Z)", "A small letter (a–z)", "A number (0–9)", "The letters must be English", "Without your name or email"], Lines(field, "met"));
        Assert.Empty(Lines(field, "wrong")); // nothing is wrong yet, something is only missing
        Type("Password1");
        Assert.Equal(["Not one of the most common passwords, such as Password1"], Lines(field, "wrong"));
        Type("Lina-Lamp-93");
        Assert.Equal(["Without your name or email"], Lines(field, "wrong"));
        Type("ضZebra93");
        Assert.Equal(["The letters must be English"], Lines(field, "wrong"));
        Type("Zebra-Lamp-93");
        Assert.Equal(7, Lines(field, "met").Length);
        Assert.Contains(": met", field.Find(".password-rules li .unseen").TextContent); // for a screen reader

        Assert.Null(value); // only leaving the field sets it: written back on every key, it could undo letters typed meanwhile
        field.Find("input").Change("Zebra-Lamp-93");
        Assert.Equal("Zebra-Lamp-93", value);
    }

    [Fact]
    public void A_password_that_is_there_already_is_shown_and_checked()
    {
        using var rig = new FormRig(LanguageState.English);
        var field = rig.Render<NewPasswordInput>(p => p.Add(f => f.Id, "p").Add(f => f.Value, "Zebra-Lamp-93").Add(f => f.Shown, true));

        Assert.Equal(("Zebra-Lamp-93", "text"), (field.Find("input").GetAttribute("value"), field.Find("input").GetAttribute("type")));
        Assert.Equal(7, Lines(field, "met").Length);
        field.Render(p => p.Add(f => f.Value, "")); // the form emptied it after it was sent
        Assert.Empty(Lines(field, "met"));
        Assert.Empty(Lines(field, "wrong"));
    }

    [Fact]
    public async Task What_is_missing_is_marked_once_the_form_was_sent()
    {
        using var rig = new FormRig(LanguageState.English);
        var field = rig.Render<NewPasswordInput>(p => p.Add(f => f.Id, "p"));
        field.Find("input").Input("Zebra");
        Assert.Empty(Lines(field, "wrong"));

        Assert.False(await field.InvokeAsync(field.Instance.Accepts));
        Assert.Equal(["At least 8 characters", "A number (0–9)"], Lines(field, "wrong"));
        Assert.Equal("true", field.Find("input").GetAttribute("aria-invalid"));

        field.Find("input").Input("Zebra-Lamp-93");
        Assert.Null(field.Find("input").GetAttribute("aria-invalid"));
        Assert.True(await field.InvokeAsync(field.Instance.Accepts));
    }

    [Fact]
    public void In_Arabic_it_says_that_the_letters_must_be_English()
    {
        using var rig = new FormRig(LanguageState.Arabic);
        var field = rig.Render<NewPasswordInput>(p => p.Add(f => f.Id, "p"));

        Assert.Contains("يجب أن تكون الأحرف إنجليزية", field.Find(".password-rules").TextContent);
        Assert.All(field.FindAll(".password-rules li"), line => Assert.True(RazorText.HasArabic(line.TextContent)));
        field.Find("input").Input("مرحبا");
        Assert.Equal(["يجب أن تكون الأحرف إنجليزية"], Lines(field, "wrong"));
    }

    [Fact]
    public void A_suggested_first_password_keeps_the_standard()
    {
        Assert.All(Enumerable.Range(0, 300), _ => Assert.Empty(PasswordStandard.Broken(FirstPassword.Suggest(), null, null)));
    }

    /// <summary>A new page with a field for a new password must use the one with the rules.</summary>
    [Fact]
    public void Every_field_for_a_new_password_shows_the_rules()
    {
        var pages = Directory.EnumerateFiles(PathOf("4. frontend", "Components"), "*.razor", SearchOption.AllDirectories)
            .Select(file => (Name: Path.GetFileName(file), Text: File.ReadAllText(file))).Where(p => p.Name != "NewPasswordInput.razor").ToList();

        Assert.Equal(["ForgotPassword.razor", "NewAccountForm.razor", "PasswordSettings.razor", "Register.razor"],
            pages.Where(p => p.Text.Contains("<NewPasswordInput @ref")).Select(p => p.Name).Order(StringComparer.Ordinal));
        var fields = pages.SelectMany(p => Regex.Matches(p.Text, "<PasswordInput [^>]*new-password[^>]*>").Select(m => Regex.Match(m.Value, "Id=\"([^\"]+)\"").Groups[1].Value));
        Assert.Equal(["f-repeated", "p-repeated", "s-pass2"], fields.Order(StringComparer.Ordinal)); // the same once more
    }
}
