using Bunit;
using frontend.Tests.Infrastructure;
using TalentBridge.Components.Shared;
using TalentBridge.Data;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>The text field with a list that narrows while typing (Components/Shared/SearchField.razor).</summary>
public class SearchFieldTests
{
    private sealed record University(string Name);

    private static readonly University[] All =
        [new("الجامعة الأردنية"), new("جامعة اليرموك"), new("Yarmouk Private University"), new("Petra University")];

    /// <summary>The field, with what the page around it knows.</summary>
    private sealed class Field : IDisposable
    {
        private readonly FormRig rig;
        public IRenderedComponent<SearchField<University>> View { get; }
        public Picked<University>? Value { get; private set; }

        public Field(Func<string, CancellationToken, Task<IReadOnlyList<University>?>>? search = null, bool other = true, int limit = int.MaxValue, string language = LanguageState.English)
        {
            rig = new FormRig(language);
            View = rig.Render<SearchField<University>>(p =>
            {
                p.Add(f => f.Id, "uni").Add(f => f.Icon, "landmark").Add(f => f.Limit, limit)
                 .Add(f => f.Search, search ?? Find).Add(f => f.Name, u => u.Name)
                 .Add(f => f.ValueChanged, value => { Value = value; });
                if (other)
                    p.Add(f => f.OtherText, name => $"Not in the list: {name}");
            });
        }

        public static Task<IReadOnlyList<University>?> Find(string typed, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<University>?>(All.Where(u => ArabicText.Matches(u.Name, typed)).ToList());

        public string Text => View.Find("input").GetAttribute("value") ?? "";
        public bool IsOpen => View.FindAll(".search-list").Count > 0;
        public List<string> Lines => View.FindAll(".search-list li").Select(li => li.TextContent.Trim()).ToList();
        public string? Marked => View.FindAll(".search-list li.active").SingleOrDefault()?.TextContent.Trim();
        public string? Problem => View.FindAll(".field-problem").SingleOrDefault()?.TextContent.Trim();

        public Field Open() { View.Find("input").Focus(); return this; }
        public Field Type(string text) { View.Find("input").Input(text); return this; }
        public Field Press(string key) { View.Find("input").KeyDown(key); return this; }
        public Field Leave() { View.Find("input").Blur(); return this; }
        public void Dispose() => rig.Dispose();
    }

    [Fact]
    public void Opening_it_shows_the_whole_list_and_typing_narrows_it()
    {
        using var field = new Field(other: false);

        Assert.Equal(All.Select(u => u.Name), field.Open().Lines);
        Assert.Equal(["Yarmouk Private University"], field.Type("univ yarm").Lines);
        Assert.Equal(["No results"], field.Type("nowhere").Lines);
    }

    [Theory]
    [InlineData("الجامعه الاردنيه")] // ه typed for ة, and ا for أ
    [InlineData("  الاردنية ")]
    public void Arabic_letters_that_are_typed_for_one_another_find_the_same_name(string typed)
    {
        using var field = new Field();

        Assert.Equal("الجامعة الأردنية", field.Open().Type(typed).Press("Enter").Value?.Name);
    }

    [Fact]
    public void A_name_is_picked_with_the_mouse()
    {
        using var field = new Field();

        field.Open().View.FindAll(".search-list li")[1].MouseDown();

        Assert.Equal((All[1], All[1].Name), (field.Value?.Item, field.Text));
        Assert.False(field.IsOpen);
        Assert.Null(field.Leave().Problem);
    }

    [Fact]
    public void The_arrow_keys_move_and_enter_picks()
    {
        using var field = new Field(other: false);

        field.Open().Press("ArrowDown").Press("ArrowDown");
        Assert.Equal(All[1].Name, field.Marked);
        Assert.Equal(field.View.Find("li.active").Id, field.View.Find("input").GetAttribute("aria-activedescendant"));
        field.Press("ArrowUp").Press("ArrowUp"); // from the first line to the last
        Assert.Equal(All[^1].Name, field.Marked);
        field.Press("Enter");

        Assert.Equal(All[^1], field.Value?.Item);
        Assert.Equal("false", field.View.Find("input").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void Enter_takes_the_first_name_while_typing_but_nothing_when_nothing_was_typed()
    {
        using var field = new Field();

        Assert.Null(field.Open().Press("Enter").Value);
        Assert.Equal("Petra University", field.Type("petra").Press("Enter").Value?.Name);
    }

    [Fact]
    public void Escape_closes_the_list()
    {
        using var field = new Field();

        Assert.False(field.Open().Press("Escape").IsOpen);
        Assert.True(field.Press("ArrowDown").IsOpen);
    }

    [Fact]
    public void Typing_after_a_choice_drops_it()
    {
        using var field = new Field();
        field.Open().Type("petra").Press("Enter");

        field.Type("petr");

        Assert.Null(field.Value);
        Assert.Equal("Choose from the list.", field.Leave().Problem);
    }

    [Fact]
    public void Leaving_with_the_whole_name_typed_picks_it()
    {
        using var field = new Field();

        field.Open().Type(" petra   UNIVERSITY ").Leave();

        Assert.Equal((new University("Petra University"), "Petra University"), (field.Value?.Item, field.Text));
    }

    [Fact]
    public void Leaving_with_a_part_of_a_name_asks_for_a_choice()
    {
        using var field = new Field();

        field.Open().Type("univ").Leave();

        Assert.Null(field.Value);
        Assert.True(field.View.Instance.Unresolved);
        Assert.Equal("Choose from the list.", field.Problem);
        Assert.Equal("true", field.View.Find("input").GetAttribute("aria-invalid"));
        Assert.Null(field.Open().Problem); // back in the field: the list is open again
        Assert.Contains("Petra University", field.Lines);
    }

    [Fact]
    public void A_name_that_nothing_matches_is_kept_when_the_field_is_left()
    {
        using var field = new Field();

        field.Open().Type("  Amman   Academy ").Leave();

        Assert.Equal(new Picked<University>("Amman Academy", null), field.Value);
        Assert.Equal("Amman Academy", field.Text);
        Assert.Null(field.Problem);
    }

    [Fact]
    public void A_name_that_others_match_can_still_be_kept_by_the_last_line()
    {
        using var field = new Field();

        Assert.Equal("Not in the list: Petra", field.Open().Type("Petra").Lines[^1]);
        field.Press("ArrowUp").Press("Enter");

        Assert.Equal(new Picked<University>("Petra", null), field.Value);
        Assert.Equal(["Petra University"], field.Type("Petra University").Lines); // it is in the list: no such line
    }

    [Fact]
    public void Without_that_line_only_a_name_from_the_list_is_accepted()
    {
        using var field = new Field(other: false);

        field.Open().Type("Amman Academy").Leave();

        Assert.Null(field.Value);
        Assert.Equal("Choose from the list.", field.Problem);
    }

    [Fact]
    public void A_late_answer_for_an_older_text_is_ignored()
    {
        var answers = new Dictionary<string, TaskCompletionSource<IReadOnlyList<University>?>>();
        using var field = new Field((typed, _) => (answers[typed] = new()).Task);

        field.Open().Type("a").Type("ab");
        answers["ab"].SetResult([new("Abu Dhabi University")]);
        field.View.WaitForAssertion(() => Assert.Equal("Abu Dhabi University", field.Marked));
        answers["a"].SetResult([new("Amman University")]);
        answers[""].SetResult([]);

        field.View.WaitForAssertion(() => Assert.Contains("Abu Dhabi University", field.Lines));
        Assert.DoesNotContain("Amman University", field.Lines);
        Assert.Equal("Abu Dhabi University", field.Press("Enter").Value?.Name);
    }

    [Fact]
    public void A_name_typed_and_left_before_the_answer_is_picked_when_the_answer_comes()
    {
        var answers = new Dictionary<string, TaskCompletionSource<IReadOnlyList<University>?>>();
        using var field = new Field((typed, _) => (answers[typed] = new()).Task);

        field.Open().Type("Petra University").Leave();
        Assert.Null(field.Problem); // still looking
        answers["Petra University"].SetResult([new("Petra University")]);

        field.View.WaitForAssertion(() => Assert.Equal("Petra University", field.Value?.Item?.Name));
    }

    [Fact]
    public void A_list_that_cannot_be_loaded_says_so_and_is_asked_for_again()
    {
        var asked = 0;
        using var field = new Field((typed, ct) => ++asked == 1 ? Task.FromResult<IReadOnlyList<University>?>(null) : Field.Find(typed, ct));

        Assert.Equal(["The list could not be loaded. Try again."], field.Open().Lines);
        field.Leave().Open();

        Assert.Equal(All.Length, field.Lines.Count);
    }

    [Fact]
    public void A_full_answer_says_that_there_may_be_more()
    {
        using var field = new Field(limit: All.Length);

        Assert.Equal("Type more to narrow the list", field.Open().Lines[^1]);
        Assert.DoesNotContain("Type more to narrow the list", field.Type("petra").Lines);
    }

    [Fact]
    public void The_texts_follow_the_language()
    {
        using var field = new Field(other: false, language: LanguageState.Arabic);

        Assert.Equal(["لا توجد نتائج"], field.Open().Type("nowhere").Lines);
        Assert.Equal("اختر من القائمة.", field.Leave().Problem);
    }
}
