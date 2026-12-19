using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.Keskonsregarde.Core;

namespace Jellyfin.Plugin.Keskonsregarde.Api;

/// <summary>Answers of the quiz.</summary>
public sealed record SuggestRequest
{
    /// <summary>Gets the user. Optional: when present, it must be the authenticated user.</summary>
    public Guid? UserId { get; init; }

    /// <summary>Gets how many movies to return, from 1 to 10.</summary>
    public int Count { get; init; } = 3;

    /// <summary>Gets the wanted watch status.</summary>
    public WatchStatus WatchStatus { get; init; }

    /// <summary>Gets the wanted running time.</summary>
    public DurationFilter Duration { get; init; }

    /// <summary>Gets the wanted mood.</summary>
    public Mood Mood { get; init; }

    /// <summary>Gets an explicit choice of genres, which takes precedence over the mood.</summary>
    public IReadOnlyList<string>? Genres { get; init; }

    /// <summary>Gets the earliest year.</summary>
    public int? MinYear { get; init; }

    /// <summary>Gets the latest year.</summary>
    public int? MaxYear { get; init; }

    /// <summary>Gets the minimum community rating, from 0 to 10.</summary>
    public double? MinCommunityRating { get; init; }

    /// <summary>Converts the request to selection criteria.</summary>
    /// <returns>The criteria.</returns>
    public SelectionCriteria ToCriteria() => new()
    {
        WatchStatus = WatchStatus,
        Duration = Duration,
        Mood = Mood,
        Genres = Genres ?? [],
        MinYear = MinYear,
        MaxYear = MaxYear,
        MinCommunityRating = MinCommunityRating
    };
}

/// <summary>A suggested movie. Deliberately has no file path.</summary>
/// <param name="Id">The item identifier.</param>
/// <param name="Name">The title.</param>
/// <param name="Year">The year.</param>
/// <param name="RuntimeMinutes">The running time.</param>
/// <param name="Genres">The genres.</param>
/// <param name="CommunityRating">The rating.</param>
/// <param name="Overview">The synopsis.</param>
/// <param name="HasPoster">Whether a poster exists.</param>
/// <param name="Differences">The criteria that are not met; empty for an exact match.</param>
public sealed record SuggestedMovie(
    Guid Id,
    string Name,
    int? Year,
    int? RuntimeMinutes,
    IReadOnlyList<string> Genres,
    double? CommunityRating,
    string? Overview,
    bool HasPoster,
    IReadOnlyList<Difference> Differences)
{
    /// <summary>Converts a movie.</summary>
    /// <param name="movie">The movie.</param>
    /// <returns>The public view.</returns>
    public static SuggestedMovie From(MovieCandidate movie)
    {
        ArgumentNullException.ThrowIfNull(movie);
        return new SuggestedMovie(
            movie.Id,
            movie.Name,
            movie.Year,
            movie.Runtime is { } runtime ? (int)Math.Round(runtime.TotalMinutes) : null,
            movie.Genres,
            movie.CommunityRating,
            movie.Overview,
            movie.HasPoster,
            movie.Differences);
    }
}

/// <summary>What the quiz can offer to the current user.</summary>
/// <param name="Genres">The genres of the movies the user may see.</param>
public sealed record GenresResponse(IReadOnlyList<string> Genres);

/// <summary>Settings needed by the Web client.</summary>
/// <param name="WebButtonEnabled">Whether to show the button.</param>
/// <param name="LibraryId">The library of the trigger videos, shown with its own icon.</param>
public sealed record ClientSettings(bool WebButtonEnabled, Guid? LibraryId);

/// <summary>A short video that can be used as a trigger, for administrators.</summary>
/// <param name="Id">The item identifier.</param>
/// <param name="Name">The title.</param>
/// <param name="Path">The path.</param>
/// <param name="RuntimeSeconds">The running time.</param>
/// <param name="ProfileName">The profile already using this video, if any.</param>
public sealed record TriggerVideo(Guid Id, string Name, string? Path, int RuntimeSeconds, string? ProfileName);
