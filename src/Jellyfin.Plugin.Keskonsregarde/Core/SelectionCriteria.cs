using System.Collections.Generic;

namespace Jellyfin.Plugin.Keskonsregarde.Core;

/// <summary>Whether the user wants to discover a movie or watch one again.</summary>
public enum WatchStatus
{
    /// <summary>No preference.</summary>
    Any = 0,

    /// <summary>Only movies the user has not watched yet.</summary>
    Unwatched = 1,

    /// <summary>Only movies the user has already watched.</summary>
    Watched = 2
}

#pragma warning disable CA1720 // "Short" and "Long" are durations here, not type names.
/// <summary>Running time buckets.</summary>
public enum DurationFilter
{
    /// <summary>No preference.</summary>
    Any = 0,

    /// <summary>Strictly less than 95 minutes.</summary>
    Short = 1,

    /// <summary>From 95 to 130 minutes, both included.</summary>
    Medium = 2,

    /// <summary>Strictly more than 130 minutes.</summary>
    Long = 3
}

#pragma warning restore CA1720

/// <summary>Moods, each mapped to a set of genres by <see cref="MoodCatalog"/>.</summary>
public enum Mood
{
    /// <summary>No preference.</summary>
    Any = 0,

    /// <summary>"Se vider la tête": comedy, animation, adventure.</summary>
    Unwind = 1,

    /// <summary>"Frisson": horror, thriller.</summary>
    Thrill = 2,

    /// <summary>"Claque visuelle": science fiction, fantasy, action.</summary>
    Spectacle = 3,

    /// <summary>"Réfléchir": drama, mystery, documentary.</summary>
    Think = 4
}

/// <summary>What the user feels like watching.</summary>
public sealed record SelectionCriteria
{
    /// <summary>Gets criteria that match every movie.</summary>
    public static SelectionCriteria Everything { get; } = new();

    /// <summary>Gets the wanted watch status.</summary>
    public WatchStatus WatchStatus { get; init; }

    /// <summary>Gets the wanted running time.</summary>
    public DurationFilter Duration { get; init; }

    /// <summary>Gets the wanted mood. Ignored when <see cref="Genres"/> is not empty.</summary>
    public Mood Mood { get; init; }

    /// <summary>Gets an explicit choice of genres, which takes precedence over <see cref="Mood"/>.</summary>
    public IReadOnlyList<string> Genres { get; init; } = [];

    /// <summary>Gets the earliest production year, included.</summary>
    public int? MinYear { get; init; }

    /// <summary>Gets the latest production year, included.</summary>
    public int? MaxYear { get; init; }

    /// <summary>Gets the minimum community rating (0 to 10), included.</summary>
    public double? MinCommunityRating { get; init; }
}
