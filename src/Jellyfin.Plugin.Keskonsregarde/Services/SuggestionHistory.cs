using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Jellyfin.Plugin.Keskonsregarde.Core;

namespace Jellyfin.Plugin.Keskonsregarde.Services;

/// <summary>In-memory, thread-safe history. Lost on restart by design: nothing about users is written to disk.</summary>
public sealed class SuggestionHistory : ISuggestionHistory
{
    /// <summary>Number of movies remembered for each user.</summary>
    public const int Capacity = 5;

    // Immutable values: AddOrUpdate may run its callback several times, so the callback must not have side effects.
    private readonly ConcurrentDictionary<Guid, ImmutableArray<Guid>> _recent = new();

    /// <inheritdoc />
    public IReadOnlyList<Guid> GetRecent(Guid userId)
        => _recent.TryGetValue(userId, out var recent) ? recent : [];

    /// <inheritdoc />
    public void Remember(Guid userId, IEnumerable<Guid> itemIds)
    {
        var added = itemIds.Distinct().ToImmutableArray();
        _recent.AddOrUpdate(userId, _ => Append([], added), (_, current) => Append(current, added));
    }

    private static ImmutableArray<Guid> Append(ImmutableArray<Guid> current, ImmutableArray<Guid> added)
        => [.. current.Where(id => !added.Contains(id)).Concat(added).TakeLast(Capacity)];
}
