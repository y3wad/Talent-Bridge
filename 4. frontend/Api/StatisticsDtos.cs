namespace TalentBridge.Api;

/// <summary>The numbers of the home pages (D105). Only the part of the signed-in role is there.</summary>
public sealed record StatisticsResponse(DateTime CountedAt, StudentStatistics? Student, RepresentativeStatistics? Representative, EvaluatorStatistics? Evaluator, AdminStatistics? Admin);

public sealed record StudentStatistics(int OpenChallenges, int Teams, int WaitingSubmissions, int Wins, int Invitations, int JobOffers);

/// <summary>JobOffers: companies only. University: universities only.</summary>
public sealed record RepresentativeStatistics(int OpenChallenges, int DecidedChallenges, int Submissions, int ToEvaluate, JobOfferStatistics? JobOffers, UniversityStatistics? University);

public sealed record JobOfferStatistics(int Sent, int Accepted);

/// <summary>Collaborations: companies' requests that wait for the lead representative (D135), 0 for a college's.</summary>
public sealed record UniversityStatistics(int Students, int TeamRequests, int MajorTransfers, int Collaborations = 0);

public sealed record EvaluatorStatistics(int ToEvaluate, int Evaluated, int WithoutResult);

public sealed record AdminStatistics(WaitingStatistics Waiting, TotalStatistics Totals, IReadOnlyList<WeekStatistics> Weeks);

/// <summary>Collaborations: companies' requests to universities without an active lead representative, which an Admin answers (D135).</summary>
public sealed record WaitingStatistics(int IdApplications, int Challenges, int SupportThreads, int Collaborations = 0);

public sealed record TotalStatistics(int Students, int Universities, int Companies, int Challenges, int Submissions);

/// <summary>A week that starts on this Sunday. The last one of the list is the current week.</summary>
public sealed record WeekStatistics(DateOnly Start, int Registrations, int Submissions);
