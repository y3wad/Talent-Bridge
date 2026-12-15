namespace backend.Models;

/// <summary>A score and feedback given to a submission by an evaluator.</summary>
public class Evaluation
{
    public int Id { get; set; }
    public int SubmissionId { get; set; }
    public int EvaluatorId { get; set; }
    public int Score { get; set; }
    public string? Feedback { get; set; }

    public Submission Submission { get; set; } = null!;
    public Evaluator Evaluator { get; set; } = null!;
}
