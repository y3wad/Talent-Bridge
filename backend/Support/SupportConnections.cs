using System.Collections.Concurrent;
using backend.Models;

namespace backend.Support;

/// <summary>
/// The support hub's open connections on this server instance, with the account behind each and the groups it is in
/// (D55). SignalR cannot list a group's members, so the service uses this to take connections out of groups when a
/// representative moves to another college, becomes or stops being the lead, is disabled, or a thread changes scope.
/// </summary>
public class SupportConnections
{
    private readonly ConcurrentDictionary<string, Entry> _entries = new();

    public void Add(string connectionId, string email, AccountRole role) =>
        _entries[connectionId] = new Entry(email, role);

    public void Remove(string connectionId) => _entries.TryRemove(connectionId, out _);

    public void Joined(string connectionId, string group)
    {
        if (_entries.TryGetValue(connectionId, out var entry))
            lock (entry.Groups) entry.Groups.Add(group);
    }

    public void Left(string connectionId, string group)
    {
        if (_entries.TryGetValue(connectionId, out var entry))
            lock (entry.Groups) entry.Groups.Remove(group);
    }

    /// <summary>Connections of an account, with the groups each is in.</summary>
    public IReadOnlyList<Connection> Of(string email) =>
        _entries.Where(e => e.Value.Email == email).Select(e => Snapshot(e.Key, e.Value)).ToList();

    /// <summary>Connections in a group.</summary>
    public IReadOnlyList<Connection> In(string group) =>
        _entries.Where(e => { lock (e.Value.Groups) return e.Value.Groups.Contains(group); })
            .Select(e => Snapshot(e.Key, e.Value)).ToList();

    private static Connection Snapshot(string id, Entry entry)
    {
        lock (entry.Groups) return new Connection(id, entry.Email, entry.Role, entry.Groups.ToList());
    }

    public record Connection(string Id, string Email, AccountRole Role, IReadOnlyList<string> Groups);

    private sealed record Entry(string Email, AccountRole Role)
    {
        public HashSet<string> Groups { get; } = new();
    }
}
