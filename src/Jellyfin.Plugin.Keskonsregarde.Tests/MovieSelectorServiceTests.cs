using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.Keskonsregarde.Core;
using Jellyfin.Plugin.Keskonsregarde.Services;
using NSubstitute;
using Xunit;
using static Jellyfin.Plugin.Keskonsregarde.Tests.TestData;

namespace Jellyfin.Plugin.Keskonsregarde.Tests;

public class MovieSelectorServiceTests
{
    private static readonly Guid _user = Guid.NewGuid();

    [Theory]
    [InlineData(WatchStatus.Unwatched, "New")]
    [InlineData(WatchStatus.Watched, "Seen")]
    [InlineData(WatchStatus.Any, "New,Seen")]
    public void Filters_by_watch_status(WatchStatus status, string expected)
        => AssertDraw(expected, new() { WatchStatus = status }, Movie("New", played: false), Movie("Seen", played: true));

    [Theory]
    [InlineData(DurationFilter.Short, "94")]
    [InlineData(DurationFilter.Medium, "130,95")]
    [InlineData(DurationFilter.Long, "131")]
    [InlineData(DurationFilter.Any, "130,131,94,95,unknown")]
    public void Filters_by_duration_including_the_bounds(DurationFilter duration, string expected)
        => AssertDraw(
            expected,
            new() { Duration = duration },
            Movie("94", 94),
            Movie("95", 95),
            Movie("130", 130),
            Movie("131", 131),
            Movie("unknown", minutes: null));

    [Theory]
    [InlineData(Mood.Unwind, "Comedy,Comédie")]
    [InlineData(Mood.Thrill, "Horror")]
    [InlineData(Mood.Spectacle, "Science-Fiction")]
    [InlineData(Mood.Think, "Drama")]
    public void Filters_by_mood_in_english_and_french(Mood mood, string expected)
        => AssertDraw(
            expected,
            new() { Mood = mood },
            Movie("Comedy", genres: "Comedy"),
            Movie("Comédie", genres: "Comédie"),
            Movie("Horror", genres: ["Western", "Horror"]),
            Movie("Science-Fiction", genres: "Science-Fiction"),
            Movie("Drama", genres: "Drama"),
            Movie("No genre"));

    [Fact]
    public void Explicit_genres_take_precedence_over_the_mood()
        => AssertDraw(
            "Western",
            new() { Mood = Mood.Thrill, Genres = ["western"] },
            Movie("Western", genres: "Western"),
            Movie("Horror", genres: "Horror"));

    [Fact]
    public void Filters_by_minimum_rating_and_ignores_unrated_movies()
        => AssertDraw(
            "Equal,Good",
            new() { MinCommunityRating = 7 },
            Movie("Good", rating: 8.5),
            Movie("Equal", rating: 7),
            Movie("Bad", rating: 6.9),
            Movie("Unrated", rating: null));

    [Fact]
    public void Filters_by_year_including_the_bounds()
        => AssertDraw(
            "1990,1999",
            new() { MinYear = 1990, MaxYear = 1999 },
            Movie("1989", year: 1989),
            Movie("1990", year: 1990),
            Movie("1999", year: 1999),
            Movie("2000", year: 2000),
            Movie("Unknown", year: null));

    [Fact]
    public void Never_returns_trigger_videos_even_when_their_profile_is_disabled()
    {
        var byId = Movie("By id");
        var byPath = Movie("By path", path: "/media/dummies/quick.mp4");
        var movie = Movie("Real movie");
        var settings = Settings(
            new TriggerProfile { Enabled = true, ItemId = byId.Id },
            new TriggerProfile { Enabled = false, VideoPath = @"\media\dummies\quick.mp4" });

        var selector = new MovieSelectorService(Repository(byId, byPath, movie), new SuggestionHistory(), settings);

        Assert.Equal(["Real movie"], selector.Draw(_user, SelectionCriteria.Everything, 10).Names());
    }

    [Fact]
    public void Returns_distinct_movies_and_no_more_than_requested()
    {
        var result = Selector(Movies(20)).Draw(_user, SelectionCriteria.Everything, 3);

        Assert.Equal(3, result.DistinctBy(movie => movie.Id).Count());
    }

    [Fact]
    public void Does_not_repeat_the_last_five_movies()
    {
        var selector = Selector(Movies(6));
        var drawn = Enumerable.Range(0, 60)
            .Select(_ => selector.Draw(_user, SelectionCriteria.Everything, 1).Single().Id)
            .ToArray();

        for (var i = 1; i < drawn.Length; i++)
        {
            Assert.DoesNotContain(drawn[i], drawn[Math.Max(0, i - 5)..i]);
        }
    }

    [Fact]
    public void Recycles_the_oldest_suggestions_when_the_pool_is_too_small()
    {
        var selector = Selector(Movies(2));
        var first = selector.Draw(_user, SelectionCriteria.Everything, 1).Single();
        var second = selector.Draw(_user, SelectionCriteria.Everything, 1).Single();
        var third = selector.Draw(_user, SelectionCriteria.Everything, 1).Single();

        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(first.Id, third.Id);
    }

    [Fact]
    public void A_simulation_leaves_no_trace_in_the_history()
    {
        var history = new SuggestionHistory();
        var selector = new MovieSelectorService(Repository(Movies(3)), history, Settings());

        selector.Draw(_user, SelectionCriteria.Everything, 1, remember: false);

        Assert.Empty(history.GetRecent(_user));
    }

    [Fact]
    public void Every_movie_can_be_drawn()
    {
        var selector = Selector(Movies(5));

        // 5 movies, 300 draws: the probability of missing one is below 1e-28.
        var seen = new HashSet<Guid>();
        for (var i = 0; i < 300; i++)
        {
            seen.Add(selector.Draw(_user, SelectionCriteria.Everything, 1, remember: false).Single().Id);
        }

        Assert.Equal(5, seen.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void Refuses_an_out_of_range_count(int count)
        => Assert.Throws<ArgumentOutOfRangeException>(() => Selector().Draw(_user, SelectionCriteria.Everything, count));

    [Fact]
    public void Always_suggests_something_whatever_the_answers()
    {
        // A small, badly documented library, and every possible combination of answers.
        MovieCandidate[] movies =
        [
            Movie("A", 88, played: true, rating: 4, year: 1960, genres: "Western"),
            Movie("B", minutes: null, played: false, rating: null, year: null),
            Movie("C", 150, played: false, rating: 8, year: 2020, genres: "Drama")
        ];

        foreach (var status in Enum.GetValues<WatchStatus>())
        {
            foreach (var duration in Enum.GetValues<DurationFilter>())
            {
                foreach (var mood in Enum.GetValues<Mood>())
                {
                    foreach (var rating in new double?[] { null, 10 })
                    {
                        var criteria = new SelectionCriteria { WatchStatus = status, Duration = duration, Mood = mood, MinCommunityRating = rating, MinYear = 2100 };
                        Assert.Equal(["A", "B", "C"], Selector(movies).Draw(_user, criteria, 3).Names());
                    }
                }
            }
        }
    }

    [Fact]
    public void Exact_matches_come_first_then_the_closest()
    {
        var result = Selector(
            Movie("Wrong mood", 90, genres: "Horror"),
            Movie("Far too long", 180, genres: "Comedy"),
            Movie("Exact", 90, genres: "Comedy"),
            Movie("A bit too long", 99, genres: "Comedy"))
            .Draw(_user, new() { Mood = Mood.Unwind, Duration = DurationFilter.Short }, 4);

        Assert.Equal(["Exact", "A bit too long", "Far too long", "Wrong mood"], result.Select(movie => movie.Name));
        Assert.Equal([[], [Difference.Duration], [Difference.Duration], [Difference.Genres]], result.Select(movie => movie.Differences));
    }

    [Fact]
    public void Says_everything_that_differs()
    {
        var movie = Selector(Movie("X", 200, played: true, rating: 2, year: 1950, genres: "Western"))
            .Draw(_user, new() { Mood = Mood.Thrill, Duration = DurationFilter.Short, WatchStatus = WatchStatus.Unwatched, MinCommunityRating = 7, MinYear = 2000 }, 3)
            .Single();

        Assert.Equal([Difference.Genres, Difference.WatchStatus, Difference.Duration, Difference.Rating, Difference.Period], movie.Differences);
    }

    [Fact]
    public void Drawing_again_prefers_something_new_that_is_close_to_a_repeat()
    {
        var selector = Selector(Movie("Exact", 90), Movie("Close", 97));
        var criteria = new SelectionCriteria { Duration = DurationFilter.Short };

        Assert.Equal("Exact", selector.Draw(_user, criteria, 1).Single().Name);
        Assert.Equal("Close", selector.Draw(_user, criteria, 1).Single().Name);
    }

    [Fact]
    public void But_a_repeat_is_better_than_another_mood()
    {
        var selector = Selector(Movie("Comedy", genres: "Comedy"), Movie("Horror", genres: "Horror"));

        Assert.All(Enumerable.Range(0, 20), _ => Assert.Equal("Comedy", selector.Draw(_user, new() { Mood = Mood.Unwind }, 1).Single().Name));
    }

    [Fact]
    public void A_horror_comedy_is_not_the_first_choice_to_unwind()
    {
        var selector = Selector(Movie("Mixed", genres: ["Comedy", "Horror"]), Movie("Pure", genres: "Comedy"));
        var result = selector.Draw(_user, new() { Mood = Mood.Unwind }, 2);

        Assert.Equal(["Pure", "Mixed"], result.Select(movie => movie.Name));
        Assert.All(result, movie => Assert.Empty(movie.Differences));
    }

    [Theory]
    [InlineData("Action & Adventure", Mood.Unwind)]
    [InlineData("Science-Fiction & Fantastique", Mood.Spectacle)]
    [InlineData("Komödie", Mood.Unwind)]
    [InlineData("Ciencia ficción", Mood.Spectacle)]
    [InlineData("Fantascienza", Mood.Spectacle)]
    [InlineData("ÉPOUVANTE-HORREUR", Mood.Thrill)]
    [InlineData("Documentário", Mood.Think)]
    public void Understands_the_genres_of_other_libraries(string genre, Mood mood)
        => AssertDraw("Match", new() { Mood = mood }, Movie("Match", genres: genre));

    [Fact]
    public void The_same_movie_in_two_libraries_is_suggested_once()
        => Assert.Single(Selector(Movie("Alien", year: 1979), Movie("ALIEN", year: 1979)).Draw(_user, SelectionCriteria.Everything, 3));

    [Fact]
    public void A_large_library_is_not_loaded_twice_for_nothing()
    {
        var repository = Repository(Movies(50));
        new MovieSelectorService(repository, new SuggestionHistory(), Settings()).Draw(_user, SelectionCriteria.Everything, 3);

        repository.ReceivedWithAnyArgs(1).GetMovies(default, default, default);
    }

    [Fact]
    public void Nothing_to_suggest_without_any_movie() => Assert.Empty(Selector().Draw(_user, new() { Mood = Mood.Think }, 3));

    private static MovieSelectorService Selector(params MovieCandidate[] movies)
        => new(Repository(movies), new SuggestionHistory(), Settings());

    private static void AssertDraw(string expected, SelectionCriteria criteria, params MovieCandidate[] movies)
        => Assert.Equal(expected, string.Join(',', Selector(movies).Draw(_user, criteria, 10).Where(movie => movie.Differences.Count == 0).Names()));
}
