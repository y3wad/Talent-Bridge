using TalentBridge.Data;

namespace TalentBridge.Api;

/// <summary>A major with its college, as a line of the list a student picks from.</summary>
public sealed record MajorChoice(int Id, string Name, string College)
{
    public static IReadOnlyList<MajorChoice> Of(IEnumerable<CollegeOption>? colleges) =>
        (colleges ?? []).SelectMany(c => c.Majors.Select(m => new MajorChoice(m.Id, m.Name, c.Name))).ToList();

    /// <summary>The majors for what was typed, by their own name or their college's.</summary>
    public static IReadOnlyList<MajorChoice> Find(IEnumerable<MajorChoice> majors, string typed) =>
        majors.Where(m => ArabicText.Matches($"{m.Name} {m.College}", typed)).ToList();
}
