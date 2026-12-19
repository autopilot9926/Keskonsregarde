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
    private const double AlmostRightGenre = 20;
    private const double WrongGenre = 65;
    private const double NoGenre = 45;
    private const double WrongWatchStatus = 45;

    private static readonly TimeSpan _shortLimit = TimeSpan.FromMinutes(95);
    private static readonly TimeSpan _longLimit = TimeSpan.FromMinutes(130);

    private readonly SelectionCriteria _criteria;
    private readonly HashSet<string> _chosenGenres;

    /// <summary>Initializes a new instance of the <see cref="CriteriaMatcher"/> class.</summary>
    /// <param name="criteria">What was asked.</param>
    public CriteriaMatcher(SelectionCriteria criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        _criteria = criteria;
        _chosenGenres = [.. criteria.Genres.SelectMany(MoodCatalog.Split)];
    }

    /// <summary>Compares a movie with the criteria.</summary>
    /// <param name="movie">The movie.</param>
    /// <returns>The distance, how appealing the movie is (0 to 1), and the criteria that are not met.</returns>
    public (double Distance, double Appeal, IReadOnlyList<Difference> Differences) Compare(MovieCandidate movie)
    {
        ArgumentNullException.ThrowIfNull(movie);

        var fit = GetFit(movie);
        var distance = 0d;
        var differences = new List<Difference>();

        Add(Difference.Genres, GenreDistance(fit));
        Add(Difference.WatchStatus, WatchStatusDistance(movie.IsPlayed));
        Add(Difference.Duration, DurationDistance(movie.Runtime));
        Add(Difference.Rating, RatingDistance(movie.CommunityRating));
        Add(Difference.Period, PeriodDistance(movie.Year));

        return (distance, ((fit ?? 0) + Quality(movie.CommunityRating)) / 2, differences);

        void Add(Difference difference, double value)
        {
            if (value > 0)
            {
                distance += value;
                differences.Add(difference);
            }
        }
    }

    // Below 5 nothing is worth recommending, and above 8.5 everything is.
    private static double Quality(double? rating) => rating is { } value ? Math.Clamp((value - 5) / 3.5, 0, 1) : 0.3;

    private static double GenreDistance(double? fit) => fit switch
    {
        null => NoGenre,
        >= MoodCatalog.GoodFit => 0,
        _ => WrongGenre - ((WrongGenre - AlmostRightGenre) * fit.Value / MoodCatalog.GoodFit)
    };

    private double? GetFit(MovieCandidate movie)
    {
        if (_chosenGenres.Count == 0)
        {
            return MoodCatalog.GetFit(_criteria.Mood, movie);
        }

        var names = movie.Genres.SelectMany(MoodCatalog.Split).ToHashSet(StringComparer.Ordinal);
        if (names.Count == 0)
        {
            return null;
        }

        // One of the chosen genres is enough; several are even better.
        var found = _chosenGenres.Count(names.Contains);
        return found == 0 ? 0 : MoodCatalog.GoodFit + ((1 - MoodCatalog.GoodFit) * found / _chosenGenres.Count);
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
