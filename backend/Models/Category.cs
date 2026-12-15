namespace backend.Models;

/// <summary>A category (major) that challenges are classified into. Name is unique.</summary>
public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    public ICollection<ChallengeCategory> Challenges { get; set; } = new List<ChallengeCategory>();
}
