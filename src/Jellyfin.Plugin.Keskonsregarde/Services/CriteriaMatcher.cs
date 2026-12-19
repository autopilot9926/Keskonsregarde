using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.Keskonsregarde.Core;

namespace Jellyfin.Plugin.Keskonsregarde.Services;

/// <summary>
/// Measures how far a movie is from what was asked. Zero is a perfect match.
/// From the most to the least important: the mood, the watch status, the running time, the rating, the period.
/// </summary>
public sealed class CriteriaMatcher
{
    private const double WrongGenre = 60;
    private const double NoGenre = 45;
    private const double WrongWatchStatus = 45;
    private const double LessTypicalGenre = 4;

    private static readonly TimeSpan _shortLimit = TimeSpan.FromMinutes(95);
    private static readonly TimeSpan _longLimit = TimeSpan.FromMinutes(130);

    private readonly SelectionCriteria _criteria;
    private readonly IReadOnlySet<string> _accepted;
    private readonly IReadOnlySet<string> _unexpected;

    /// <summary>Initializes a new instance of the <see cref="CriteriaMatcher"/> class.</summary>
    /// <param name="criteria">What was asked.</param>
    public CriteriaMatcher(SelectionCriteria criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        _criteria = criteria;
        _accepted = MoodCatalog.GetAcceptedGenres(criteria);
        _unexpected = MoodCatalog.GetUnexpectedGenres(criteria);
    }

    /// <summary>Compares a movie with the criteria.</summary>
    /// <param name="movie">The movie.</param>
    /// <returns>The distance, and the criteria that are not met.</returns>
    public (double Distance, IReadOnlyList<Difference> Differences) Compare(MovieCandidate movie)
    {
        ArgumentNullException.ThrowIfNull(movie);

        var distance = 0d;
        var differences = new List<Difference>();

        Add(Difference.Genres, GenreDistance(movie.Genres, out var lessTypical));
        Add(Difference.WatchStatus, WatchStatusDistance(movie.IsPlayed));
        Add(Difference.Duration, DurationDistance(movie.Runtime));
        Add(Difference.Rating, RatingDistance(movie.CommunityRating));
        Add(Difference.Period, PeriodDistance(movie.Year));

        // Still a match: it only comes after the others.
        return (lessTypical ? distance + LessTypicalGenre : distance, differences);

        void Add(Difference difference, double value)
        {
            if (value > 0)
            {
                distance += value;
                differences.Add(difference);
            }
        }
    }

    private double GenreDistance(IReadOnlyList<string> genres, out bool lessTypical)
    {
        lessTypical = false;
        if (_accepted.Count == 0)
        {
            return 0;
        }

        var names = genres.SelectMany(MoodCatalog.Split).ToList();
        if (names.Count == 0)
        {
            return NoGenre;
        }

        if (!names.Any(_accepted.Contains))
        {
            return WrongGenre;
        }

        // A horror comedy is a comedy, but not the first choice to unwind.
        lessTypical = names.Any(_unexpected.Contains);
        return 0;
    }

    private double WatchStatusDistance(bool? isPlayed) => _criteria.WatchStatus switch
    {
        WatchStatus.Unwatched when isPlayed != false => WrongWatchStatus,
        WatchStatus.Watched when isPlayed != true => WrongWatchStatus,
        _ => 0
    };

    private double DurationDistance(TimeSpan? runtime)
    {
        if (_criteria.Duration == DurationFilter.Any)
        {
            return 0;
        }

        if (runtime is not { } value)
        {
            return 20;
        }

        // Short is strictly below its limit and Long strictly above: see DurationFilter.
        var matches = _criteria.Duration switch
        {
            DurationFilter.Short => value < _shortLimit,
            DurationFilter.Medium => value >= _shortLimit && value <= _longLimit,
            _ => value > _longLimit
        };

        var limit = _criteria.Duration switch
        {
            DurationFilter.Short => _shortLimit,
            DurationFilter.Medium => value < _shortLimit ? _shortLimit : _longLimit,
            _ => _longLimit
        };

        return matches ? 0 : Math.Min(40, 5 + Math.Abs((value - limit).TotalMinutes));
    }

    private double RatingDistance(double? rating)
    {
        if (_criteria.MinCommunityRating is not { } minimum || rating >= minimum)
        {
            return 0;
        }

        return rating is { } value ? Math.Min(30, 5 + ((minimum - value) * 10)) : 12;
    }

    private double PeriodDistance(int? year)
    {
        if (_criteria.MinYear is null && _criteria.MaxYear is null)
        {
            return 0;
        }

        if (year is not { } value)
        {
            return 12;
        }

        var gap = Math.Max((_criteria.MinYear ?? value) - value, value - (_criteria.MaxYear ?? value));
        return gap <= 0 ? 0 : Math.Min(25, 5 + gap);
    }
}
