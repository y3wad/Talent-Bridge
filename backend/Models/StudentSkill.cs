namespace backend.Models;

/// <summary>A skill on a student's profile. Composite key: (StudentEmail, SkillId).</summary>
public class StudentSkill
{
    private string _studentEmail = string.Empty;

    public string StudentEmail
    {
        get => _studentEmail;
        set => _studentEmail = EmailNormalizer.Normalize(value);
    }

    public int SkillId { get; set; }

    public Student Student { get; set; } = null!;
    public Skill Skill { get; set; } = null!;
}
