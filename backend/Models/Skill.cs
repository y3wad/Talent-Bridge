namespace backend.Models;

/// <summary>A skill used on student profiles and in challenge requirements. Name is unique.</summary>
public class Skill
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
