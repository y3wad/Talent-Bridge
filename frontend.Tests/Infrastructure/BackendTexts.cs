using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace frontend.Tests.Infrastructure;

/// <summary>A text in the backend's code that can reach a user as an error, with <see cref="Value"/> for each part that is filled in.</summary>
public sealed record BackendText(string Text, string Where)
{
    public const string Value = "{}";
}

/// <summary>
/// Reads from the backend's source every error title that the API can answer with (D110), and the rules of its request bodies.
/// It works the safe way round: a sentence counts as a title unless the code around it shows that no user gets it, such as a
/// log line or a check at startup. So a title written in a new way is found too, and at worst a sentence that is no title
/// has to be named here.
/// </summary>
public static class BackendTexts
{
    /// <summary>What these files write is for an email, the database or Swagger, never an API error.</summary>
    private static readonly string[] OtherFiles = ["Email/", "Data/", "Migrations/", "Common/OpenApiSetup.cs"];

    public static List<BackendText> Titles { get; } = [.. Files().SelectMany(f => TitlesIn(f.Name, f.Text))];

    /// <summary>The rules on the fields of the request bodies: the field's name and the attribute, such as Email and MaxLength.</summary>
    public static List<(string Field, string Rule)> FieldRules { get; } = [.. Files().SelectMany(f => RulesIn(f.Text)).Distinct()];

    private static IEnumerable<(string Name, string Text)> Files()
    {
        var backend = Path.Combine(RazorText.Repository, "backend");
        return Directory.EnumerateFiles(backend, "*.cs", SearchOption.AllDirectories)
            .Select(file => (Name: Path.GetRelativePath(backend, file).Replace('\\', '/'), File: file))
            .Where(f => !f.Name.StartsWith("obj/") && !f.Name.StartsWith("bin/"))
            .OrderBy(f => f.Name, StringComparer.Ordinal)
            .Select(f => (f.Name, File.ReadAllText(f.File)));
    }

    // ---------- titles ----------

    public static IEnumerable<BackendText> TitlesIn(string file, string source)
    {
        if (OtherFiles.Any(file.StartsWith))
            yield break;
        foreach (var node in CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes().OfType<ExpressionSyntax>())
        {
            if (node.Parent is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AddExpression } || TextOf(node) is not { } text)
                continue; // no text, or a piece of a longer one
            text = text.Trim();
            if (text.Any(char.IsAsciiLetter) && (IsGivenAsTitle(node) || IsSentence(text) && !IsForSomeoneElse(node, file)))
                yield return new(text, $"{file}:{node.GetLocation().GetLineSpan().StartLinePosition.Line + 1}");
        }
    }

    /// <summary>The text that an expression writes. "Try again in 4 minutes." is left out: the site counts the wait down itself.</summary>
    private static string? TextOf(ExpressionSyntax node) => node switch
    {
        LiteralExpressionSyntax { RawKind: (int)SyntaxKind.StringLiteralExpression } literal => literal.Token.ValueText,
        InterpolatedStringExpressionSyntax text => string.Concat(text.Contents.Select(part => part switch
        {
            InterpolatedStringTextSyntax written => written.TextToken.ValueText,
            InterpolationSyntax { Expression: var filled } => IsWait(filled) ? "" : BackendText.Value,
            _ => "",
        })),
        BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AddExpression } sum when TextOf(sum.Left) is not null || TextOf(sum.Right) is not null =>
            (TextOf(sum.Left) ?? BackendText.Value) + (TextOf(sum.Right) ?? (IsWait(sum.Right) ? "" : BackendText.Value)),
        _ => null,
    };

    private static bool IsWait(ExpressionSyntax node) => node is InvocationExpressionSyntax call && NameOf(call) == "TryAgainIn";

    /// <summary>A capital letter or a filled-in part first, more than one word, and a full stop at the end.</summary>
    private static bool IsSentence(string text) =>
        (char.IsAsciiLetterUpper(text[0]) || text.StartsWith(BackendText.Value)) && text.Contains(' ') && text[^1] is '.' or '!' or '?';

    /// <summary>Fail(error, "…"), Problem(title: "…"), Title = "…" and the hub's errors: a title however it is written.</summary>
    private static bool IsGivenAsTitle(ExpressionSyntax node)
    {
        var place = Outside(node);
        return place switch
        {
            ArgumentSyntax { NameColon.Name.Identifier.Text: "title" } => true,
            ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax call } argument when NameOf(call) == "Fail" => call.ArgumentList.Arguments.IndexOf(argument) == 1,
            ArgumentSyntax { Parent.Parent: ObjectCreationExpressionSyntax made } => made.Type.ToString() == "HubException",
            AssignmentExpressionSyntax { Left: IdentifierNameSyntax { Identifier.Text: "Title" }, Parent.Parent: ObjectCreationExpressionSyntax made } => made.Type.ToString() == "ProblemDetails",
            _ => false,
        };
    }

    /// <summary>The first thing around a text that is not only a choice between texts.</summary>
    private static SyntaxNode? Outside(SyntaxNode node)
    {
        var place = node.Parent;
        while (place is ConditionalExpressionSyntax or ParenthesizedExpressionSyntax or SwitchExpressionArmSyntax or SwitchExpressionSyntax)
            place = place.Parent;
        return place;
    }

    /// <summary>A log line, a line on the console, a reason inside sign-in, a note, the wait, or an exception that no service hands on as a title.</summary>
    private static bool IsForSomeoneElse(SyntaxNode node, string file) => node.Ancestors().Any(around => around switch
    {
        InvocationExpressionSyntax call => NameOf(call) is var name && (name.StartsWith("Log") || name.StartsWith("WriteLine"))
            || call.Expression.ToString() is "context.Fail"
            || name == "Cancel" && file.EndsWith("/MajorTransferService.cs"), // the note on a cancelled transfer: Data/TransferNotes.cs
        // The rules of teams, invitations and offers are answered as titles: catch (InvalidOperationException ex) … ex.Message
        ObjectCreationExpressionSyntax made => made.Type.ToString() is var type && type.EndsWith("Exception") && type != "HubException"
            && !(type is "InvalidOperationException" or "KeyNotFoundException" && file.StartsWith("Models/")),
        AttributeSyntax => true,
        MethodDeclarationSyntax method => method.Identifier.Text == "TryAgainIn"
            || method.Identifier.Text == "Problem" && file == "Auth/NewPassword.cs", // a rule on a field: Api/FieldErrors.cs (PasswordStandardTests)
        _ => false,
    });

    private static string NameOf(InvocationExpressionSyntax call) => call.Expression switch
    {
        MemberAccessExpressionSyntax member => member.Name.Identifier.Text,
        MemberBindingExpressionSyntax afterNull => afterNull.Name.Identifier.Text, // pending?.Cancel(…)
        SimpleNameSyntax name => name.Identifier.Text,
        _ => "",
    };

    // ---------- the rules of the request bodies ----------

    private static IEnumerable<(string, string)> RulesIn(string source) =>
        from request in CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>()
        where request.Identifier.Text.EndsWith("Request")
        from field in (request.ParameterList?.Parameters.Select(p => (p.Identifier.Text, p.AttributeLists)) ?? [])
            .Concat(request.Members.OfType<PropertyDeclarationSyntax>().Select(p => (p.Identifier.Text, p.AttributeLists)))
        from list in field.AttributeLists
        from rule in list.Attributes
        select (field.Text, rule.Name.ToString());
}
