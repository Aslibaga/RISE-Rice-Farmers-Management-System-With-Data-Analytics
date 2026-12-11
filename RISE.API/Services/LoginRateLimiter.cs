using System.Collections.Concurrent;

namespace RISE.API.Services;

/// <summary>
/// In-memory fixed-window limiter for failed login attempts.
/// Phase 1 hardening: no external dependency, process-local state.
/// </summary>
public sealed class LoginRateLimiter
{
    private sealed class Entry
    {
        public int Failures;
        public DateTime WindowStartUtc;
    }

    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly int _maxFailures;
    private readonly TimeSpan _window;

    public LoginRateLimiter(int maxFailures = 5, int windowMinutes = 15)
    {
        _maxFailures = maxFailures;
        _window = TimeSpan.FromMinutes(windowMinutes);
    }

    public bool IsLocked(string key)
    {
        if (!_entries.TryGetValue(key, out var entry)) return false;
        if (DateTime.UtcNow - entry.WindowStartUtc > _window)
        {
            _entries.TryRemove(key, out _);
            return false;
        }
        return entry.Failures >= _maxFailures;
    }

    public int RemainingSeconds(string key)
    {
        if (!_entries.TryGetValue(key, out var entry)) return 0;
        var remaining = _window - (DateTime.UtcNow - entry.WindowStartUtc);
        return remaining > TimeSpan.Zero ? (int)Math.Ceiling(remaining.TotalSeconds) : 0;
    }

    public void RecordFailure(string key)
    {
        var now = DateTime.UtcNow;
        _entries.AddOrUpdate(key,
            _ => new Entry { Failures = 1, WindowStartUtc = now },
            (_, existing) =>
            {
                if (now - existing.WindowStartUtc > _window)
                    return new Entry { Failures = 1, WindowStartUtc = now };
                existing.Failures++;
                return existing;
            });
    }

    public void Clear(string key) => _entries.TryRemove(key, out _);
}
