using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.Keskonsregarde.Core;

/// <summary>Server-independent view of a movie.</summary>
public sealed record MovieCandidate
{
    /// <summary>Gets the library item identifier.</summary>
    public required Guid Id { get; init; }

    /// <summary>Gets the title.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the file path. Server side only: never returned by the API to regular users.</summary>
    public string? Path { get; init; }

    /// <summary>Gets the production year.</summary>
    public int? Year { get; init; }

    /// <summary>Gets the running time.</summary>
    public TimeSpan? Runtime { get; init; }

    /// <summary>Gets the genres.</summary>
    public IReadOnlyList<string> Genres { get; init; } = [];

    /// <summary>Gets a value indicating whether the file is in 4K.</summary>
    public bool Is4K { get; init; }

    /// <summary>Gets the name of the saga the movie belongs to.</summary>
    public string? Saga { get; init; }

    /// <summary>Gets the community rating.</summary>
    public double? CommunityRating { get; init; }

    /// <summary>Gets the synopsis.</summary>
    public string? Overview { get; init; }

    /// <summary>Gets a value indicating whether the movie has a poster.</summary>
    public bool HasPoster { get; init; }

    /// <summary>Gets whether the user watched the movie, or null when it was not looked up.</summary>
    public bool? IsPlayed { get; init; }

    /// <summary>Gets the criteria that the movie does not meet; empty when it matches everything.</summary>
    public IReadOnlyList<Difference> Differences { get; init; } = [];
}

/// <summary>A criterion that a suggested movie does not meet.</summary>
public enum Difference
{
    /// <summary>Another mood, or other genres.</summary>
    Genres,

    /// <summary>Already watched instead of new, or the other way round.</summary>
    WatchStatus,

    /// <summary>Another running time.</summary>
    Duration,

    /// <summary>A lower rating, or none.</summary>
    Rating,

    /// <summary>Another period.</summary>
    Period
}
