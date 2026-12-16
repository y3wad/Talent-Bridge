namespace backend.Models;

/// <summary>
/// A major (field of study) taught by a <see cref="College"/> (D55). Students pick one from their university's list,
/// which places them in its college. The name is unique within the university, ignoring case. A major may link to a
/// challenge <see cref="Category"/>, which recommendations then send to the AI instead of the major's own name.
/// </summary>
public class Major
{
    /// <summary>Longest name, in characters.</summary>
    public const int MaxNameLength = 150;

    public int Id { get; set; }
    public int CollegeId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int? CategoryId { get; set; }

    public College College { get; set; } = null!;
    public Category? Category { get; set; }
    public ICollection<Student> Students { get; set; } = new List<Student>();
}
