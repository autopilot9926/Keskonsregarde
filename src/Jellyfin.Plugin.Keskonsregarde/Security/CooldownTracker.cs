using System;
using System.Collections.Concurrent;

namespace Jellyfin.Plugin.Keskonsregarde.Security;

/// <summary>Thread-safe anti-bounce: lets one action through per key and per period.</summary>
public sealed class CooldownTracker
{
    private const int PruneThreshold = 256;

    private readonly ConcurrentDictionary<string, DateTimeOffset> _blockedUntil = new(StringComparer.Ordinal);
    private readonly TimeProvider _clock;

    /// <summary>Initializes a new instance of the <see cref="CooldownTracker"/> class.</summary>
    /// <param name="clock">The clock.</param>
    public CooldownTracker(TimeProvider clock)
    {
        _clock = clock;
    }

    /// <summary>Starts a cooldown unless one is already running.</summary>
    /// <param name="key">The key, such as a session identifier.</param>
    /// <param name="cooldown">The duration.</param>
    /// <returns>True when the caller may proceed.</returns>
    public bool TryEnter(string key, TimeSpan cooldown)
    {
        var now = _clock.GetUtcNow();
        var until = now + cooldown;

        if (_blockedUntil.Count >= PruneThreshold)
        {
            Prune(now);
        }

        while (true)
        {
            if (_blockedUntil.TryAdd(key, until))
            {
                return true;
            }

            if (!_blockedUntil.TryGetValue(key, out var current))
            {
                continue;
            }

            if (current > now)
            {
                return false;
            }

            // Only one of several concurrent callers wins this exchange.
            if (_blockedUntil.TryUpdate(key, until, current))
            {
                return true;
            }
        }
    }

    /// <summary>Ends a cooldown early.</summary>
    /// <param name="key">The key.</param>
    public void Release(string key) => _blockedUntil.TryRemove(key, out _);

    private void Prune(DateTimeOffset now)
    {
        foreach (var entry in _blockedUntil)
        {
            if (entry.Value <= now)
            {
                // Removes the pair only if its value has not changed in the meantime.
                _blockedUntil.TryRemove(entry);
            }
        }
    }
}
