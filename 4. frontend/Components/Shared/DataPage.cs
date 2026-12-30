using Microsoft.AspNetCore.Components;
using TalentBridge.Api;
using TalentBridge.Services;

namespace TalentBridge.Components.Shared;

/// <summary>
/// The base of the pages that show the API's data. Pass <see cref="Leaving"/> to the calls that only read: they are
/// cancelled when the visitor leaves the page. Calls that change something run to their end.
/// </summary>
public abstract class DataPage : TranslatedComponent
{
    private readonly CancellationTokenSource leaving = new();

    [Inject] protected ApiClient Api { get; set; } = default!;
    [Inject] protected NavigationManager Nav { get; set; } = default!;
    [Inject] protected VisitorClock Clock { get; set; } = default!;

    protected CancellationToken Leaving => leaving.Token;

    /// <summary>A deadline as a date and time of the visitor.</summary>
    protected string When(DateTime utc) => L.DateAndTime(Clock.ToLocal(utc));

    /// <summary>The day, in the visitor's time zone.</summary>
    protected string Day(DateTime utc) => L.Date(Clock.ToLocal(utc));

    /// <summary>متبقٍ 3 أيام, or 3 days left.</summary>
    protected string TimeLeft(DateTime deadline) => deadline <= Clock.UtcNow
        ? L.T("انتهت المهلة", "The deadline has passed")
        : L.T($"متبقٍ {L.Duration(deadline - Clock.UtcNow)}", $"{L.Duration(deadline - Clock.UtcNow)} left");

    /// <summary>When a challenge that is over ended. One that was closed early has a deadline that is still to come (D48).</summary>
    protected string Ended(DateTime deadline) => deadline <= Clock.UtcNow
        ? L.T($"انتهى في {Day(deadline)}", $"Ended on {Day(deadline)}")
        : L.T("أُغلق قبل آخر موعد له", "Closed before its deadline");

    /// <summary>Less than three days are left.</summary>
    protected bool IsUrgent(DateTime deadline) => deadline - Clock.UtcNow < TimeSpan.FromDays(3);

    protected override void OnDispose() => leaving.Cancel();
}
