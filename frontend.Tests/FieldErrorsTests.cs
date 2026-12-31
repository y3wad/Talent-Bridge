using Bunit;
using frontend.Tests.Infrastructure;
using TalentBridge.Api;
using TalentBridge.Components.Shared;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>The messages on single fields of a refused form (D110).</summary>
public class FieldErrorsTests
{
    /// <summary>What ASP.NET answers for each rule that a request of the backend uses.</summary>
    private static readonly Dictionary<string, string> Rules = new()
    {
        ["Required"] = "The Name field is required.",
        ["MaxLength"] = "The field Name must be a string or array type with a maximum length of '200'.",
        ["MinLength"] = "The field Name must be a string or array type with a minimum length of '8'.",
        ["NewPassword"] = "The new password needs at least 8 characters.", // and six more: PasswordStandardTests
        ["Range"] = "The field Name must be between 1 and 100.",
        ["EmailAddress"] = "The Name field is not a valid e-mail address.",
        ["AllowedValues"] = "The Name field does not equal any of the values specified in AllowedValuesAttribute.",
    };

    [Fact]
    public void Every_field_and_rule_of_the_backend_has_its_texts()
    {
        var rules = BackendTexts.FieldRules.Where(r => r.Field.Length > 0).ToList();

        Assert.True(rules.Count > 60, $"Only {rules.Count} rules were found: does the reader still understand the backend?");
        Assert.Empty(rules.Select(r => r.Field).Distinct().Except(FieldErrors.KnownNames));
        Assert.Empty(rules.Select(r => r.Rule).Distinct().Except(Rules.Keys));
        Assert.All(Rules.Values, message =>
        {
            Assert.True(RazorText.HasArabic(FieldErrors.InPlainWords(message, english: false) ?? ""), message);
            Assert.NotNull(FieldErrors.InPlainWords(message, english: true));
        });
    }

    [Theory]
    [InlineData("Password", "The field Password must be a string or array type with a minimum length of '8'.", "كلمة المرور: أقل حد هو \u20688\u2069.", "Password: At least \u20688\u2069.")]
    [InlineData("FullName", "The FullName field is required.", "الاسم الكامل: مطلوب.", "Full name: Required.")]
    [InlineData("MajorId", "The field MajorId must be between 1 and 2147483647.", "التخصص: اختر قيمة من القائمة.", "Major: Choose a value from the list.")]
    [InlineData("Rewards[1].Amount", "The field Amount must be between 0.01 and 99999999.99.", "المبلغ (2): يجب أن تكون القيمة بين \u20680.01\u2069 و\u206899999999.99\u2069.", "Amount (2): Must be between \u20680.01\u2069 and \u206899999999.99\u2069.")]
    [InlineData("$.deadline", "The JSON value could not be converted to System.DateTime. Path: $.deadline | LineNumber: 0 | BytePositionInLine: 20.", "آخر موعد: هذه القيمة غير صحيحة.", "Deadline: This value is not valid.")]
    [InlineData("", "A non-empty request body is required.", "لم تصل بيانات النموذج. حاول مرة أخرى.", "The form data was not received. Try again.")]
    [InlineData("NewField", "Something new.", "NewField: Something new.", "NewField: Something new.")]
    public void The_page_shows_them_in_its_own_language(string field, string message, string arabic, string english)
    {
        Assert.Equal([arabic], Shown(LanguageState.Arabic, new() { [field] = [message] }));
        Assert.Equal([english], Shown(LanguageState.English, new() { [field] = [message] }));
    }

    [Fact]
    public void A_value_that_cannot_be_read_is_named_once()
    {
        var errors = new Dictionary<string, string[]>
        {
            ["request"] = ["The request field is required."],
            ["$.deadline"] = ["The JSON value could not be converted to System.DateTime. Path: $.deadline | LineNumber: 0 | BytePositionInLine: 20."],
        };

        Assert.Equal(["Deadline: This value is not valid."], Shown(LanguageState.English, errors));
    }

    /// <summary>"Full name", not "FullName" (D134).</summary>
    [Fact]
    public void Every_field_has_a_name_that_people_read() =>
        Assert.All(FieldErrors.KnownNames, name => Assert.Matches("^[A-Z][a-z']*( |:|-|$)", Assert.Single(Shown(LanguageState.English, new() { [name] = ["The Name field is required."] }))));

    private static List<string> Shown(string language, Dictionary<string, string[]> errors)
    {
        using var rig = new FormRig(language);
        var problem = rig.Render<ApiProblem>(p => p.Add(c => c.Error, new ApiError(400, "One or more validation errors occurred.", null, errors, null, default)));
        return problem.FindAll(".api-problem-fields li").Select(li => string.Join(' ', li.TextContent.Split(' ', '\n', '\r').Where(w => w.Length > 0))).ToList();
    }
}
