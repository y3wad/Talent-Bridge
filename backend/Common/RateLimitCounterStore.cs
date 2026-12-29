namespace backend.Common;

/// <summary>
/// Fixed-window counters per key, kept in memory with a bound (D82). A key's window starts at its first count and
/// the entry expires when the window ends. The store holds at most <c>maxEntries</c> keys: when it is full, expired
/// entries go first, then the oldest. The counters belong to this server process and start empty after a restart.
/// </summary>
public sealed class RateLimitCounterStore
{
    private sealed class Entry(string key)
    {
        public string Key { get; } = key;
        public int Count;
        public DateTimeOffset WindowStart;
    }

    private readonly TimeSpan _window;
    private readonly int _maxEntries;
    private readonly TimeProvider _time;
    private readonly Dictionary<string, LinkedListNode<Entry>> _entries = new(StringComparer.Ordinal);
    // Ordered by window start, oldest first: expiry and eviction both take from the front.
    private readonly LinkedList<Entry> _byAge = new();
    private readonly Lock _lock = new();

    public RateLimitCounterStore(TimeSpan window, int maxEntries, TimeProvider? time = null)
    {
        _window = window > TimeSpan.Zero ? window : TimeSpan.FromMinutes(1);
        _maxEntries = Math.Max(1, maxEntries);
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Keys held now, expired ones included until they are cleaned up.</summary>
    public int Count
    {
        get { lock (_lock) return _entries.Count; }
    }

    /// <summary>The key's count in its current window, and the time left in that window (zero when none).</summary>
    public (int Count, TimeSpan RetryAfter) Peek(string key)
    {
        lock (_lock)
        {
            var now = _time.GetUtcNow();
            if (!_entries.TryGetValue(key, out var node) || Expired(node.Value, now))
                return (0, TimeSpan.Zero);
            return (node.Value.Count, node.Value.WindowStart + _window - now);
        }
    }

    /// <summary>Adds one to the key's count, starting a new window when the last one ended; returns the new count.</summary>
    public int Increment(string key)
    {
        lock (_lock)
        {
            var now = _time.GetUtcNow();
            if (_entries.TryGetValue(key, out var node))
            {
                if (!Expired(node.Value, now))
                    return ++node.Value.Count;
                _byAge.Remove(node);
                _entries.Remove(key);
            }

            RemoveExpired(now);
            while (_entries.Count >= _maxEntries && _byAge.First is { } oldest)
            {
                _byAge.RemoveFirst();
                _entries.Remove(oldest.Value.Key);
            }

            var entry = new Entry(key) { Count = 1, WindowStart = now };
            _entries[key] = _byAge.AddLast(entry);
            return 1;
        }
    }

    /// <summary>Takes one back from the key's count in its current window, when what was counted did not happen after all.</summary>
    public void Decrement(string key)
    {
        lock (_lock)
        {
            if (_entries.TryGetValue(key, out var node) && !Expired(node.Value, _time.GetUtcNow()) && node.Value.Count > 0)
                node.Value.Count--;
        }
    }

    /// <summary>Forgets the key (for example after a successful login).</summary>
    public void Reset(string key)
    {
        lock (_lock)
        {
            if (_entries.Remove(key, out var node))
                _byAge.Remove(node);
        }
    }

    private bool Expired(Entry entry, DateTimeOffset now) => now >= entry.WindowStart + _window;

    private void RemoveExpired(DateTimeOffset now)
    {
        while (_byAge.First is { } first && Expired(first.Value, now))
        {
            _byAge.RemoveFirst();
            _entries.Remove(first.Value.Key);
        }
    }
}
