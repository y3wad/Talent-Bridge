namespace backend.Models;

/// <summary>
/// One evaluator's score and feedback for a submission (D48). Each evaluator writes at most one evaluation per
/// submission and can change it until the result. The score (0 to 100) is seen only by the posting organization and
/// Admins; the team sees only the two feedback texts, after the result.
/// </summary>
public class Evaluation
{
    public const int MinScore = 0;
    public const int MaxScore = 100;

    // Used by EF Core when loading from the database.
    private Evaluation() { }

    public Evaluation(int submissionId, int evaluatorId, int score, string whatWorkedWell, string whatToImprove)
    {
        SubmissionId = submissionId;
        EvaluatorId = evaluatorId;
        CreatedAt = DateTime.UtcNow;
        Set(score, whatWorkedWell, whatToImprove);
    }

    public int Id { get; private set; }
    public int SubmissionId { get; private set; }
    public int EvaluatorId { get; private set; }

    /// <summary>Overall score, 0 to 100.</summary>
    public int Score { get; private set; }

    /// <summary>Required: what the team did well.</summary>
    public string WhatWorkedWell { get; private set; } = string.Empty;

    /// <summary>Required: what the team should improve.</summary>
    public string WhatToImprove { get; private set; } = string.Empty;

    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public Submission Submission { get; private set; } = null!;
    public Evaluator Evaluator { get; private set; } = null!;

    /// <summary>The evaluator changes the evaluation. The service allows it only before the result.</summary>
    public void Update(int score, string whatWorkedWell, string whatToImprove)
    {
        Set(score, whatWorkedWell, whatToImprove);
        UpdatedAt = DateTime.UtcNow;
    }

    private void Set(int score, string whatWorkedWell, string whatToImprove)
    {
        if (score is < MinScore or > MaxScore)
            throw new ArgumentOutOfRangeException(nameof(score), $"The score must be between {MinScore} and {MaxScore}.");
        if (string.IsNullOrWhiteSpace(whatWorkedWell))
            throw new ArgumentException("\"What worked well\" is required.", nameof(whatWorkedWell));
        if (string.IsNullOrWhiteSpace(whatToImprove))
            throw new ArgumentException("\"What to improve\" is required.", nameof(whatToImprove));

        Score = score;
        WhatWorkedWell = whatWorkedWell.Trim();
        WhatToImprove = whatToImprove.Trim();
    }
}
