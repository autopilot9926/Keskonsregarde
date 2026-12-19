using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using Jellyfin.Plugin.Keskonsregarde.Core;
using Jellyfin.Plugin.Keskonsregarde.Security;

namespace Jellyfin.Plugin.Keskonsregarde.Services;

/// <summary>
/// Selection engine shared by the Web quiz and the trigger videos.
/// Movies that match everything are drawn at random. When there are not enough of them, the closest ones
/// complete the draw, so the result is empty only when the user has access to no movie at all.
/// </summary>
public sealed class MovieSelectorService : IMovieSelector
{
    // A repeat is worse than a movie a few minutes too long, but better than a movie of another mood.
    private const double RepeatPenalty = 25;

    // Draws vary even among the movies that only come close.
    private const double Jitter = 8;

    private readonly IMediaRepository _repository;
    private readonly ISuggestionHistory _history;
    private readonly ISettingsProvider _settings;

    /// <summary>Initializes a new instance of the <see cref="MovieSelectorService"/> class.</summary>
    /// <param name="repository">The media library.</param>
    /// <param name="history">The anti-repetition history.</param>
    /// <param name="settings">The settings, used to exclude trigger videos.</param>
    public MovieSelectorService(IMediaRepository repository, ISuggestionHistory history, ISettingsProvider settings)
    {
        _repository = repository;
        _history = history;
        _settings = settings;
    }

    /// <inheritdoc />
    public IReadOnlyList<MovieCandidate> Draw(Guid userId, SelectionCriteria criteria, int count, bool remember = true)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, InputRules.MaxCount);

        var matcher = new CriteriaMatcher(criteria);
        var recent = _history.GetRecent(userId);

        // Usually enough, and much lighter than loading a large library.
        var picked = Pick(
            Rank(_repository.GetMovies(userId, criteria.WatchStatus, criteria.MinCommunityRating), matcher, recent).Where(entry => entry.Score == 0),
            count);

        if (picked.Count < count)
        {
            picked = Pick(Rank(GetEveryMovie(userId, criteria.WatchStatus), matcher, recent), count);
        }

        if (remember && picked.Count > 0)
        {
            _history.Remember(userId, picked.Select(movie => movie.Id));
        }

        return picked;
    }

    private static List<MovieCandidate> Pick(IEnumerable<(MovieCandidate Movie, double Score)> ranked, int count)
        => [.. ranked
            .OrderBy(entry => entry.Score)
            .ThenBy(_ => RandomNumberGenerator.GetInt32(int.MaxValue))
            .Select(entry => entry.Movie)
            .DistinctBy(movie => movie.Id)

            // The same movie may be in two libraries, in HD and in 4K for example.
            .DistinctBy(movie => (movie.Name.ToUpperInvariant(), movie.Year))
            .Take(count)];

    // When the watch status matters, each half is asked separately: this is how it is known for each movie.
    private IEnumerable<MovieCandidate> GetEveryMovie(Guid userId, WatchStatus wanted)
        => wanted == WatchStatus.Any
            ? _repository.GetMovies(userId, WatchStatus.Any, null)
            : _repository.GetMovies(userId, WatchStatus.Unwatched, null).Concat(_repository.GetMovies(userId, WatchStatus.Watched, null));

    private List<(MovieCandidate Movie, double Score)> Rank(
        IEnumerable<MovieCandidate> movies, CriteriaMatcher matcher, IReadOnlyList<Guid> recent)
    {
        // Disabled profiles count too: their videos are still not movies.
        var triggers = _settings.Current.Profiles;
        var ages = recent.Select((id, index) => (id, index)).ToDictionary(pair => pair.id, pair => pair.index);

        return [.. movies
            .Where(movie => !triggers.Any(trigger => trigger.Matches(movie.Id, movie.Path)))
            .Select(movie =>
            {
                var (distance, differences) = matcher.Compare(movie);
                var score = differences.Count > 0 ? distance + (RandomNumberGenerator.GetInt32(1000) * Jitter / 1000) : distance;
                if (ages.TryGetValue(movie.Id, out var age))
                {
                    // Oldest suggestions first.
                    score += RepeatPenalty + age;
                }

                return (movie with { Differences = differences }, score);
            })];
    }
}
