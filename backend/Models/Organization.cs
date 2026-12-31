namespace backend.Models;

/// <summary>A company or a university. <see cref="Type"/> tells them apart.</summary>
public class Organization
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public OrganizationType Type { get; set; }

    /// <summary>True for a university that signed a collaboration agreement. Always false for companies.</summary>
    public bool IsPartner { get; set; }

    /// <summary>Can be empty for a university created from a student application.</summary>
    public string? City { get; set; }

    /// <summary>Email domain of its members, for example "example.edu.jo". Required for partner universities.</summary>
    public string? EmailDomain { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Representative> Representatives { get; set; } = new List<Representative>();
    public ICollection<Evaluator> Evaluators { get; set; } = new List<Evaluator>();
    public ICollection<Student> Students { get; set; } = new List<Student>();
    public ICollection<College> Colleges { get; set; } = new List<College>();
    public ICollection<Challenge> PostedChallenges { get; set; } = new List<Challenge>();
    public ICollection<Challenge> TargetedChallenges { get; set; } = new List<Challenge>();

    /// <summary>Universities only: companies' requests to run a challenge together (D135).</summary>
    public ICollection<Collaboration> Collaborations { get; set; } = new List<Collaboration>();
    public ICollection<Team> Teams { get; set; } = new List<Team>();
    public ICollection<JobOffer> JobOffers { get; set; } = new List<JobOffer>();
}
