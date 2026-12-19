using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.Keskonsregarde.Core;
using NSubstitute;

namespace Jellyfin.Plugin.Keskonsregarde.Tests;

internal static class TestData
{
    public static MovieCandidate Movie(
        string name = "Movie",
        int? minutes = 100,
        bool? played = false,
        double? rating = 7,
        int? year = 2000,
        string? path = null,
        params string[] genres) => new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            Path = path ?? $"/media/movies/{name}.mkv",
            Year = year,
            Runtime = minutes is { } value ? TimeSpan.FromMinutes(value) : null,
            Genres = genres,
            CommunityRating = rating,
            IsPlayed = played
        };

    public static MovieCandidate[] Movies(int count)
        => [.. Enumerable.Range(1, count).Select(i => Movie($"Movie {i}"))];

    public static IMediaRepository Repository(params MovieCandidate[] movies)
    {
        var repository = Substitute.For<IMediaRepository>();
        // Like the real one: filters, and only knows the watch status that was asked for.
        repository.GetMovies(Arg.Any<Guid>(), Arg.Any<WatchStatus>(), Arg.Any<double?>()).Returns(call =>
        {
            var status = call.Arg<WatchStatus>();
            var rating = call.Arg<double?>();
            return movies
                .Where(movie => status == WatchStatus.Any || movie.IsPlayed == (status == WatchStatus.Watched))
                .Where(movie => rating is null || movie.CommunityRating >= rating)
                .Select(movie => status == WatchStatus.Any ? movie with { IsPlayed = null } : movie)
                .ToArray();
        });
        repository.CanUserPlay(Arg.Any<Guid>(), Arg.Any<Guid>()).Returns(true);
        return repository;
    }

    public static ISettingsProvider Settings(params TriggerProfile[] profiles)
        => Settings(new PluginSettings { TriggersEnabled = true, Profiles = profiles });

    public static ISettingsProvider Settings(PluginSettings settings)
    {
        var provider = Substitute.For<ISettingsProvider>();
        provider.Current.Returns(settings);
        return provider;
    }

    public static IEnumerable<string> Names(this IEnumerable<MovieCandidate> movies)
        => movies.Select(movie => movie.Name).Order(StringComparer.Ordinal);
}
