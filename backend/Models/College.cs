namespace backend.Models;

/// <summary>
/// A college (faculty) of a university (D55). Its representatives handle its students' support threads and keep its
/// list of <see cref="Majors"/>; a student's college follows from their major. The name is unique within the
/// university, ignoring case.
/// </summary>
public class College
{
    /// <summary>Longest name, in characters.</summary>
    public const int MaxNameLength = 150;

    public int Id { get; set; }
    public int UniversityId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Organization University { get; set; } = null!;
    public ICollection<Major> Majors { get; set; } = new List<Major>();
    public ICollection<Representative> Representatives { get; set; } = new List<Representative>();

    /// <summary>The college's evaluators (D64).</summary>
    public ICollection<Evaluator> Evaluators { get; set; } = new List<Evaluator>();

    /// <summary>The university's challenges that belong to this college (D64).</summary>
    public ICollection<Challenge> Challenges { get; set; } = new List<Challenge>();
}
