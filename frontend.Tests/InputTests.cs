using System.Text.RegularExpressions;
using frontend.Tests.Infrastructure;

namespace frontend.Tests;

/// <summary>What is typed stays typed, also on a slow connection.</summary>
public partial class InputTests
{
    public static TheoryData<string> Files() => new(
        Directory.EnumerateFiles(Path.Combine(RazorText.Frontend, "Components"), "*.razor", SearchOption.AllDirectories)
            .Where(file => TypingField().IsMatch(File.ReadAllText(file)))
            .Select(file => Path.GetRelativePath(RazorText.Frontend, file).Replace('\\', '/')));

    /// <summary>
    /// <c>value="@text" @oninput="..."</c> sends every key to the server and draws the answer back into the field. Over a
    /// real network that answer is older than what the field holds by then, and letters are lost (seen in Edge with
    /// 100 ms each way: every password typed at a normal speed was wrong). <c>@bind</c> does not do that, with or
    /// without <c>@bind:event="oninput"</c>.
    /// </summary>
    [Theory]
    [MemberData(nameof(Files))]
    public void A_text_field_does_not_get_its_value_back_on_every_key(string file) =>
        Assert.DoesNotContain(TypingField().Matches(File.ReadAllText(Path.Combine(RazorText.Frontend, file))), field => WritesBack(field.Value));

    [Theory]
    [InlineData("<input id=\"a\" value=\"@Text\" @oninput=\"e => Set(e)\" />", true)]
    [InlineData("<textarea value=\"@Text\"\n   @oninput=\"Set\"></textarea>", true)]
    [InlineData("<input @bind=\"text\" @bind:event=\"oninput\" />", false)]
    [InlineData("<input @bind:get=\"Text\" @bind:set=\"Set\" @bind:event=\"oninput\" placeholder=\"@L.T(\"عدد > 0\", \"More than 0\")\" />", false)]
    [InlineData("<input type=\"range\" value=\"@score\" @oninput=\"Set\" />", false)] // nothing is typed into a slider
    public void The_check_finds_such_a_field(string source, bool expected) =>
        Assert.Equal(expected, TypingField().Matches(source).Any(field => WritesBack(field.Value)));

    private static bool WritesBack(string field) =>
        ValueAttribute().IsMatch(field) && field.Contains("@oninput=") && !field.Contains("type=\"range\"");

    // an <input> or <textarea> tag; a ">" inside quotes does not end it
    [GeneratedRegex("""<(?:input|textarea)\b(?:"[^"]*"|[^">])*>""")]
    private static partial Regex TypingField();

    [GeneratedRegex(@"\svalue=")]
    private static partial Regex ValueAttribute();
}
