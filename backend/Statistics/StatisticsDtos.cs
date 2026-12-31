namespace backend.Statistics;

/// <summary>
/// The numbers for the signed-in user's home page (D105). Only the part of the own role is filled, and it counts only what
/// this user may see: at a university, its college representatives and evaluators only their college.
/// </summary>
/// <param name="CountedAt">When the numbers were counted. The same answer is given for up to a minute.</param>
/// <param name="Student">For a student.</param>
/// <param name="Representative">For a representative.</param>
/// <param name="Evaluator">For an evaluator.</param>
/// <param name="Admin">For an Admin.</param>
public record StatisticsResponse(
    DateTime CountedAt,
    StudentStatistics? Student = null,
    RepresentativeStatistics? Representative = null,
    EvaluatorStatistics? Evaluator = null,
    AdminStatistics? Admin = null);

/// <param name="OpenChallenges">Challenges the student can join now.</param>
/// <param name="Teams">Teams the student is a member of, now and before.</param>
/// <param name="WaitingSubmissions">Submissions without a result yet.</param>
/// <param name="Wins">Submissions that won.</param>
/// <param name="Invitations">Invitations to answer.</param>
/// <param name="JobOffers">Job offers to answer.</param>
public record StudentStatistics(int OpenChallenges, int Teams, int WaitingSubmissions, int Wins, int Invitations, int JobOffers);

/// <param name="OpenChallenges">Open, with the deadline still ahead.</param>
/// <param name="DecidedChallenges">With a winner.</param>
/// <param name="Submissions">Submissions to all challenges, now and before.</param>
/// <param name="ToEvaluate">Submissions that nobody has scored yet, although scoring has started.</param>
/// <param name="JobOffers">Companies only.</param>
/// <param name="University">Universities only.</param>
public record RepresentativeStatistics(int OpenChallenges, int DecidedChallenges, int Submissions, int ToEvaluate,
    JobOfferStatistics? JobOffers, UniversityStatistics? University);

/// <param name="Sent">Students who got an offer, without the withdrawn ones.</param>
/// <param name="Accepted">Those who accepted it.</param>
public record JobOfferStatistics(int Sent, int Accepted);

/// <param name="Students">Of the university; for a college representative, of the college.</param>
/// <param name="TeamRequests">Teams that wait for an answer about representing the university, while it can still be given.</param>
/// <param name="MajorTransfers">Transfers that wait for this representative.</param>
/// <param name="Collaborations">Companies' requests that wait for this representative (D135): 0 for a college's, who only read them.</param>
public record UniversityStatistics(int Students, int TeamRequests, int MajorTransfers, int Collaborations);

/// <param name="ToEvaluate">Submissions that nobody has scored yet, although scoring has started.</param>
/// <param name="Evaluated">Submissions this evaluator has scored.</param>
/// <param name="WithoutResult">Challenges past their deadline, or closed, whose submissions still wait for a winner.</param>
public record EvaluatorStatistics(int ToEvaluate, int Evaluated, int WithoutResult);

/// <param name="Waiting">What waits for an Admin.</param>
/// <param name="Totals">What the platform has.</param>
/// <param name="Weeks">The last 12 weeks, the current one last. A week starts on Sunday, in UTC.</param>
public record AdminStatistics(WaitingStatistics Waiting, TotalStatistics Totals, IReadOnlyList<WeekStatistics> Weeks);

/// <param name="IdApplications">ID applications to review.</param>
/// <param name="Challenges">Challenges in the review queue.</param>
/// <param name="SupportThreads">Open threads that no Admin has taken.</param>
/// <param name="Collaborations">Companies' requests to universities without an active lead, which an Admin answers (D135).</param>
public record WaitingStatistics(int IdApplications, int Challenges, int SupportThreads, int Collaborations);

public record TotalStatistics(int Students, int Universities, int Companies, int Challenges, int Submissions);

/// <param name="Start">The Sunday the week starts on.</param>
/// <param name="Registrations">Student accounts created in the week, approved ID applications included.</param>
/// <param name="Submissions">Submissions sent in the week.</param>
public record WeekStatistics(DateOnly Start, int Registrations, int Submissions);
