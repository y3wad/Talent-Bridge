using System.Text.RegularExpressions;

namespace frontend.Tests.Infrastructure;

/// <summary>One call of the site to the API, as written in its source: <c>PUT api/teams/{}</c>. An ID is a <c>{}</c>.</summary>
public sealed record SiteCall(string Method, string Path, string Where);

/// <summary>
/// Reads from the source of the site which API endpoints and hub methods it calls (D121). Only what a page can reach counts:
/// a component that no page shows, or a method that nobody calls, is left out.
/// </summary>
public sealed partial class SiteCalls
{
    /// <summary>What the site's source says where a value is only known while it runs, such as an ID.</summary>
    public const string Value = "{}";

    private readonly Dictionary<string, string> files;
    private readonly HashSet<string> reached = [];                                   // the files of components that a page shows
    private readonly HashSet<(string File, int Start)> used = [];                    // the methods in .cs files that something calls
    private readonly Dictionary<string, List<(int Start, int End, string Name)>> members = [];

    public List<SiteCall> Calls { get; } = [];
    public HashSet<string> HubMethods { get; } = [];
    /// <summary>Calls whose address this reader does not understand.</summary>
    public List<string> Unreadable { get; } = [];

    /// <param name="files">The source files: name and text.</param>
    public SiteCalls(IReadOnlyDictionary<string, string> files)
    {
        this.files = files.ToDictionary(f => f.Key, f => Comments().Replace(f.Value, m => m.Value.StartsWith('"') ? m.Value : new string(' ', m.Length)));
        foreach (var (file, text) in this.files.Where(f => f.Key.EndsWith(".cs")))
            members[file] = MembersOf(text);
        FindReached();

        foreach (var (file, text) in this.files)
        {
            foreach (Match call in ApiCall().Matches(text).Where(c => IsUsed(file, c.Index)))
            {
                var arguments = Split(text, call.Index + call.Length);
                var fixedVerb = call.Groups["verb"].Value switch { "GetFile" => "Get", "PostForm" or "PostWithToken" => "Post", "PutForm" => "Put", var verb => verb };
                Add(file, call.Index, fixedVerb.Length > 0 ? fixedVerb : arguments[0]["HttpMethod.".Length..], arguments[fixedVerb.Length > 0 ? 0 : 1]);
            }
            HubMethods.UnionWith(HubCall().Matches(text).Where(c => IsUsed(file, c.Index)).Select(c => c.Groups[1].Value));
        }
    }

    private void Add(string file, int at, string verb, string address)
    {
        if (address == "path" && file.EndsWith("ApiClient.cs"))
            return; // the client's own methods hand on what they were given
        foreach (var path in Read(address, file, at, []).Select(p => p.Split('?')[0]).Distinct())
        {
            if (path.StartsWith("api/"))
                Calls.Add(new(verb.ToUpperInvariant(), path, file));
            else
                Unreadable.Add($"{file}: {verb} {address}");
        }
    }

    // ---------- what an address in the source can be ----------

    /// <summary>The addresses that a C# expression can stand for. <see cref="Value"/> when it is only known while the site runs.</summary>
    /// <param name="at">Where the expression is in the file: a name means what stands last before it.</param>
    private List<string> Read(string code, string file, int at, HashSet<string> open)
    {
        code = code.Trim();
        while (code.StartsWith('(') && EndOf(code, 0) == code.Length - 1)
            code = code[1..^1].Trim();
        if (code.StartsWith('"') || code.StartsWith("$\""))
            return EndOf(code, 0) == code.Length - 1 ? ReadText(code, file, at, open) : [Value];
        if (Choice(code) is var (yes, no))
            return [.. Read(yes, file, at, open), .. Read(no, file, at, open)];
        if (code.StartsWith("Query.Of("))
            return Read(Split(code, "Query.Of(".Length)[0], file, at, open);
        var here = $"{file} {at} {code}";
        if (!open.Add(here))
            return [Value]; // stands for itself: a value that is handed on
        try
        {
            if (OfType().Match(code) is { Success: true } other)
                return ReadOfType(other.Groups[1].Value, other.Groups[2].Value, open);
            return Name().IsMatch(code) ? ReadName(code, file, at, open) : [Value];
        }
        finally
        {
            open.Remove(here);
        }
    }

    /// <summary>JobOfferResponse.List, VerificationResponse.ListOf(…): a text that one of the site's types gives.</summary>
    private List<string> ReadOfType(string type, string member, HashSet<string> open)
    {
        foreach (var (file, text) in files.Where(f => f.Key.EndsWith(".cs")))
        {
            // the type's own member: the first one with this name after the type's
            var start = Regex.Match(text, $@"\b(?:record|class)\s+{type}\b");
            if (start.Success && new Regex($@"\bstring\s+{member}\s*(?:\([^)]*\)\s*)?=>?\s*").Match(text, start.Index) is { Success: true } found)
                return Read(UntilSemicolon(text, found.Index + found.Length), file, found.Index, open);
        }
        return [Value];
    }

    /// <summary>A name in a component: its own text, a parameter that other components fill in, or a parameter of a method.</summary>
    private List<string> ReadName(string name, string file, int at, HashSet<string> open)
    {
        var text = files[file];
        if (Regex.Match(text, $@"\[Parameter[^\]]*\]\s*public\s+string\??\s+{name}\b").Success)
        {
            var given = new List<string>();
            foreach (var (parent, markup) in files.Where(f => reached.Contains(f.Key)))
                foreach (Match tag in Regex.Matches(markup, $@"<{Path.GetFileNameWithoutExtension(file)}\b"))
                    if (Attribute(markup, tag.Index + tag.Length, name) is { } value)
                        given.AddRange(value.StartsWith('@') ? Read(value[1..], parent, tag.Index, open) : [value]);
            return given.Count > 0 ? given.Distinct().ToList() : [Value];
        }
        // the text itself: a value of this method, or a property anywhere in the component
        var own = Regex.Matches(text, $@"\b(?:string\??|var)\s+{name}\s*=>?\s*");
        var method = Regex.Matches(text, @"\b(\w+)(?:<\w+>)?\((?=[^()]*\bstring\??\s+" + name + @"\b)").LastOrDefault(m => m.Index < at);
        if ((own.LastOrDefault(m => m.Index < at) ?? own.FirstOrDefault()) is { } last && !(method?.Index > last.Index))
            return Read(UntilSemicolon(text, last.Index + last.Length), file, last.Index, open);
        if (method is null)
            return [Value];

        // a parameter of a method: what the calls of the method give it
        var place = Split(text, method.Index + method.Length).FindIndex(p => Regex.IsMatch(p, $@"^string\??\s+{name}\b"));
        var calls = Regex.Matches(text, $@"(?<!\.)\b{method.Groups[1].Value}(?:<\w+>)?\(").Where(c => c.Index != method.Index)
            .Select(c => (c.Index, Arguments: Split(text, c.Index + c.Length))).Where(c => c.Arguments.Count > place)
            .SelectMany(c => Read(c.Arguments[place], file, c.Index, open)).Distinct().ToList();
        return calls.Count > 0 ? calls : [Value];
    }

    private List<string> ReadText(string code, string file, int place, HashSet<string> open)
    {
        if (code.StartsWith('"'))
            return [code[1..^1]];
        List<string> made = [""];
        for (var at = 2; at < code.Length - 1; at++)
        {
            if (code[at] != '{')
            {
                made = made.ConvertAll(m => m + code[at]);
                continue;
            }
            var end = EndOf(code, at);
            var parts = Read(code[(at + 1)..end], file, place, open);
            made = [.. made.SelectMany(m => parts.Select(p => m + p))];
            at = end;
        }
        return made;
    }

    // ---------- what a page can reach ----------

    private void FindReached()
    {
        var words = new HashSet<string>();
        foreach (var (file, text) in files.Where(f => f.Value.Contains("@page \"") || f.Key.EndsWith("App.razor")))
            Reach(file, text);

        for (var before = -1; before != words.Count;)
        {
            before = words.Count;
            foreach (var (file, text) in files.Where(f => f.Key.EndsWith(".razor") && !reached.Contains(f.Key) && words.Contains(Path.GetFileNameWithoutExtension(f.Key))))
                Reach(file, text);
            foreach (var (file, text) in files.Where(f => members.ContainsKey(f.Key)))
                foreach (var (start, end, _) in members[file].Where(m => words.Contains(m.Name) && used.Add((file, m.Start))))
                    words.UnionWith(Words().Matches(text[(start + 1)..end]).Select(w => w.Value));
        }

        void Reach(string file, string text)
        {
            reached.Add(file);
            words.UnionWith(Words().Matches(text).Select(w => w.Value));
        }
    }

    private bool IsUsed(string file, int position) => reached.Contains(file)
        || members.TryGetValue(file, out var own) && own.Any(m => m.Start <= position && position < m.End && used.Contains((file, m.Start)));

    /// <summary>The methods and properties of a .cs file. Each reaches to the next one.</summary>
    private static List<(int, int, string)> MembersOf(string text)
    {
        var found = Member().Matches(text).ToList();
        return found.Select((m, i) => (m.Groups[1].Index, i + 1 < found.Count ? found[i + 1].Index : text.Length, m.Groups[1].Value)).ToList();
    }

    // ---------- reading C# as text ----------

    /// <summary>The arguments of a call, from the position after its bracket.</summary>
    private static List<string> Split(string text, int from)
    {
        var arguments = new List<string>();
        var start = from;
        for (var at = from; at < text.Length; at++)
        {
            if (text[at] is ',' or ')')
            {
                arguments.Add(text[start..at].Trim());
                start = at + 1;
                if (text[at] == ')')
                    break;
            }
            else
                at = EndOf(text, at);
        }
        return arguments;
    }

    private static string UntilSemicolon(string text, int from)
    {
        var at = from;
        while (at < text.Length && text[at] != ';')
            at = EndOf(text, at) + 1;
        return text[from..Math.Min(at, text.Length)];
    }

    /// <summary>on ? "enable" : "disable", as its two values.</summary>
    private static (string Yes, string No)? Choice(string code)
    {
        int? asked = null;
        for (var at = 0; at < code.Length; at++)
        {
            if (code[at] == '?' && code.AsSpan(at).StartsWith("? "))
                asked ??= at;
            else if (code[at] == ':' && asked is { } question)
                return (code[(question + 1)..at], code[(at + 1)..]);
            else
                at = EndOf(code, at);
        }
        return null;
    }

    /// <summary>Where the text or the bracket that starts here ends. Any other character ends where it starts.</summary>
    private static int EndOf(string text, int at)
    {
        if (text[at] == '"' || text[at] == '$' && at + 1 < text.Length && text[at + 1] == '"')
        {
            var filled = text[at] == '$';
            for (at += filled ? 2 : 1; at < text.Length && text[at] != '"'; at++)
            {
                if (text[at] == '\\')
                    at++;
                else if (filled && text[at] == '{')
                    at = EndOf(text, at);
            }
            return at;
        }
        if (text[at] is not ('(' or '[' or '{'))
            return at;
        for (at++; at < text.Length && text[at] is not (')' or ']' or '}'); at++)
            at = EndOf(text, at);
        return at;
    }

    /// <summary>The value of one attribute of a component's tag, or null when it is not there.</summary>
    private static string? Attribute(string markup, int at, string name)
    {
        while (at < markup.Length && markup[at] != '>')
        {
            if (AttributeStart().Match(markup, at) is not { Success: true } next || next.Index != at)
            {
                at++;
                continue;
            }
            var quote = next.Groups[2].Value[0];
            var start = at + next.Length;
            var end = start;
            while (markup[end] != quote)
                end = (markup[end] == '(' ? EndOf(markup, end) : end) + 1;
            if (next.Groups[1].Value == name)
                return markup[start..end];
            at = end + 1;
        }
        return null;
    }

    // Texts are found too, so that // inside an address is not taken for a comment.
    [GeneratedRegex("""@\*.*?\*@|<!--.*?-->|/\*.*?\*/|"(?:[^"\\\r\n]|\\.)*"|(?<![:"])//[^\r\n]*""", RegexOptions.Singleline)]
    private static partial Regex Comments();

    [GeneratedRegex(@"\b[Aa]pi\.(?<verb>Get|Post|Put|Delete|GetFile|PostForm|PutForm|PostWithToken)Async(?:<(?:[^<>()]|<[^<>]*>)*>)?\(|\b(?:SendCheckedAsync|SendRawAsync|SendAsync|Build)(?:<[^<>()]*>)?\((?=HttpMethod\.)")]
    private static partial Regex ApiCall();

    [GeneratedRegex("""\.(?:InvokeAsync|SendAsync)\("([A-Z]\w+)"[,)]""")]
    private static partial Regex HubCall();

    [GeneratedRegex(@"(?:public|private|internal|protected)\s[^;={}()""]*?\b(\w+)(?:<\w+>)?\s*(?=\(|=>|\{)")]
    private static partial Regex Member();

    [GeneratedRegex(@"^([A-Z]\w+)\.([A-Z]\w+)(?:\(.*\))?$", RegexOptions.Singleline)]
    private static partial Regex OfType();

    [GeneratedRegex(@"^\w+$")]
    private static partial Regex Name();

    [GeneratedRegex(@"\w+")]
    private static partial Regex Words();

    [GeneratedRegex("""\s([\w@:-]+)=(["'])""")]
    private static partial Regex AttributeStart();
}
