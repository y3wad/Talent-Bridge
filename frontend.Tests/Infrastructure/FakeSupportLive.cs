using TalentBridge.Api;
using TalentBridge.Services;

namespace frontend.Tests.Infrastructure;

/// <summary>The live connection of the support pages, without a hub: a test says what happens on it.</summary>
public sealed class FakeSupportLive : ISupportLive
{
    public bool IsLost { get; private set; }
    public bool Opened { get; private set; }
    /// <summary>The conversations that are listened to now.</summary>
    public List<int> Joined { get; } = [];

    public event Action? StateChanged;
    public event Action<MessageResponse>? MessageAdded;
    public event Action<ThreadSummaryResponse>? ThreadChanged;
    public event Action? Missed;

    public void Open() => Opened = true;
    public Task JoinAsync(int threadId) { Joined.Add(threadId); return Task.CompletedTask; }
    public void Leave(int threadId) => Joined.Remove(threadId);

    public void Say(MessageResponse message) => MessageAdded?.Invoke(message);
    public void Change(ThreadSummaryResponse thread) => ThreadChanged?.Invoke(thread);
    public void Miss() => Missed?.Invoke();
    public void SetLost(bool lost) { IsLost = lost; StateChanged?.Invoke(); }
    /// <summary>Nobody listens any more.</summary>
    public bool IsQuiet => (MessageAdded, ThreadChanged, Missed, StateChanged) == (null, null, null, null);
}
