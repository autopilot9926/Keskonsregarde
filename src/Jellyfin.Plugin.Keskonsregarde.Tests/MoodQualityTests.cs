using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Jellyfin.Plugin.Keskonsregarde.Core;
using Jellyfin.Plugin.Keskonsregarde.Services;
using Xunit;
using Xunit.Abstractions;
using static Jellyfin.Plugin.Keskonsregarde.Tests.TestData;

namespace Jellyfin.Plugin.Keskonsregarde.Tests;

/// <summary>
/// Checks the moods against well-known movies, described as metadata providers do.
/// The last column is what people expect: U(nwind), T(hrill), S(pectacle), K (think). Lower case: acceptable, not expected.
/// </summary>
public class MoodQualityTests(ITestOutputHelper output)
{
    private const string Library = """
        Snow White and the Seven Dwarfs|1937|7.1|83|Fantasy,Animation,Family|U
        Fantasia|1940|7.2|124|Animation,Family,Music|U
        Pinocchio|1940|7.1|88|Animation,Family|U
        Bambi|1942|7.0|70|Animation,Drama,Family|U
        Cinderella|1950|7.0|74|Family,Fantasy,Animation,Romance|U
        Alice in Wonderland|1951|7.2|75|Animation,Family,Fantasy,Adventure|U
        Peter Pan|1953|7.2|77|Animation,Family,Adventure,Fantasy|U
        Sleeping Beauty|1959|6.9|75|Fantasy,Animation,Romance,Family|U
        The Sword in the Stone|1963|7.1|79|Animation,Family,Fantasy,Adventure|U
        Mary Poppins|1964|7.6|139|Comedy,Family,Fantasy|U
        The Jungle Book|1967|7.3|78|Family,Animation,Adventure|U
        Robin Hood|1973|7.2|83|Animation,Family,Adventure|U
        The Black Cauldron|1985|6.4|80|Animation,Family,Fantasy,Adventure|U
        The Little Mermaid|1989|7.4|83|Animation,Family,Fantasy|U
        Aladdin|1992|7.7|90|Animation,Family,Adventure,Fantasy,Romance|U
        The Lion King|1994|8.3|89|Family,Animation,Drama,Adventure|U
        Toy Story|1995|8.0|81|Family,Comedy,Animation,Adventure|U
        Shrek|2001|7.7|90|Animation,Comedy,Fantasy,Adventure,Family|U
        Frozen|2013|7.2|102|Animation,Family,Adventure,Fantasy|U
        Coco|2017|8.2|105|Family,Animation,Music,Adventure|U
        Airplane!|1980|7.3|88|Comedy|U
        Dumb and Dumber|1994|6.6|107|Comedy|U
        The Grand Budapest Hotel|2014|8.0|100|Comedy,Drama|Uk
        Mamma Mia!|2008|6.7|108|Comedy,Romance,Music|U
        Night at the Museum|2006|6.5|108|Action,Adventure,Comedy,Family,Fantasy|Us
        Groundhog Day|1993|7.6|101|Romance,Fantasy,Drama,Comedy|U
        The Hangover|2009|7.3|100|Comedy|U
        Asterix and Obelix Mission Cleopatra|2002|7.0|107|Family,Fantasy,Adventure,Comedy|U
        The Intouchables|2011|8.3|112|Drama,Comedy|Uk
        Rush Hour|1998|7.0|98|Action,Comedy,Crime|U
        Raiders of the Lost Ark|1981|7.9|115|Adventure,Action|Su
        Avatar|2009|7.6|162|Action,Adventure,Fantasy,Science Fiction|S
        Dune|2021|7.8|155|Science Fiction,Adventure|S
        Mad Max Fury Road|2015|7.6|121|Action,Adventure,Science Fiction|S
        Blade Runner 2049|2017|7.5|164|Science Fiction,Drama|Sk
        Interstellar|2014|8.4|169|Adventure,Drama,Science Fiction|Sk
        Inception|2010|8.4|148|Action,Science Fiction,Adventure|S
        The Matrix|1999|8.2|136|Action,Science Fiction|S
        The Fellowship of the Ring|2001|8.4|179|Adventure,Fantasy,Action|Su
        Star Wars|1977|8.2|121|Adventure,Action,Science Fiction|S
        2001 A Space Odyssey|1968|8.1|149|Science Fiction,Mystery,Adventure|Sk
        Gladiator|2000|8.2|155|Action,Drama,Adventure|S
        Gravity|2013|7.2|91|Science Fiction,Thriller,Drama|Stk
        1917|2019|8.0|119|War,History,Thriller,Drama|kst
        Jurassic Park|1993|8.0|127|Adventure,Science Fiction|S
        Pacific Rim|2013|6.9|131|Action,Science Fiction,Adventure|S
        Spider-Man Into the Spider-Verse|2018|8.4|117|Animation,Action,Adventure,Science Fiction|Su
        Doctor Strange|2016|7.4|115|Action,Adventure,Fantasy,Science Fiction|S
        John Wick|2014|7.4|101|Action,Thriller|St
        Edge of Tomorrow|2014|7.6|114|Action,Science Fiction|S
        Alien|1979|8.2|117|Horror,Science Fiction|Ts
        The Shining|1980|8.2|144|Horror,Thriller|T
        Halloween|1978|7.6|91|Horror,Thriller|T
        Hereditary|2018|7.3|128|Horror,Mystery,Thriller|T
        The Conjuring|2013|7.5|112|Horror,Thriller|T
        Get Out|2017|7.6|104|Mystery,Thriller,Horror|T
        Se7en|1995|8.4|127|Crime,Mystery,Thriller|Tk
        The Silence of the Lambs|1991|8.3|119|Crime,Drama,Thriller|Tk
        Prisoners|2013|8.1|153|Drama,Thriller,Crime|Tk
        Shutter Island|2010|8.2|138|Drama,Thriller,Mystery|Tk
        Panic Room|2002|6.8|111|Crime,Drama,Thriller|Tk
        It|2017|7.2|135|Horror,Thriller|T
        Shaun of the Dead|2004|7.5|99|Horror,Comedy|tu
        Scary Movie|2000|6.4|88|Comedy|U
        Coraline|2009|7.9|100|Animation,Family,Fantasy|u
        The Godfather|1972|8.7|175|Drama,Crime|K
        The Shawshank Redemption|1994|8.7|142|Drama,Crime|K
        12 Angry Men|1957|8.5|97|Drama|K
        Schindler's List|1993|8.6|195|Drama,History,War|K
        Her|2013|7.9|126|Romance,Science Fiction,Drama|K
        Eternal Sunshine of the Spotless Mind|2004|8.1|108|Science Fiction,Drama,Romance|K
        Arrival|2016|7.6|116|Drama,Science Fiction,Mystery|Ks
        Parasite|2019|8.5|133|Comedy,Thriller,Drama|Kt
        Grave of the Fireflies|1988|8.4|89|Animation,Drama,War|K
        Free Solo|2018|7.9|100|Documentary|K
        March of the Penguins|2005|7.0|80|Documentary,Family|k
        Oppenheimer|2023|8.1|181|Drama,History|K
        Moonlight|2016|7.4|111|Drama|K
        Anatomy of a Fall|2023|7.6|152|Drama,Mystery,Thriller,Crime|Kt
        Titanic|1997|7.9|194|Drama,Romance|K
        Dirty Dancing|1987|7.5|100|Drama,Music,Romance|k
        Notting Hill|1999|7.3|124|Romance,Comedy,Drama|U
        Ghost|1990|7.2|127|Fantasy,Drama,Thriller,Mystery,Romance|ktu
        Edward Scissorhands|1990|7.7|105|Fantasy,Drama,Romance|k
        Fast & Furious|2009|6.7|107|Action,Crime,Thriller|Stu
        Planet Earth Concert|1965|6.0|90|Documentary,Music|k
        """;

    // As a French library names them.
    private static readonly Dictionary<string, string> _french = new()
    {
        ["Adventure"] = "Aventure", ["Comedy"] = "Comédie", ["Documentary"] = "Documentaire", ["Drama"] = "Drame",
        ["Family"] = "Familial", ["Fantasy"] = "Fantastique", ["History"] = "Histoire", ["Horror"] = "Horreur",
        ["Music"] = "Musique", ["Mystery"] = "Mystère", ["Science Fiction"] = "Science-Fiction", ["War"] = "Guerre"
    };

    public static TheoryData<Mood, char> Moods => new()
    {
        { Mood.Unwind, 'U' }, { Mood.Thrill, 'T' }, { Mood.Spectacle, 'S' }, { Mood.Think, 'K' }
    };

    [Theory]
    [MemberData(nameof(Moods))]
    public void Each_mood_accepts_the_right_movies_and_no_others(Mood mood, char letter)
    {
        var mistakes = new List<string>();
        foreach (var (movie, expected) in Films(french: false))
        {
            var fit = MoodCatalog.GetFit(mood, movie) ?? 0;
            if (expected.Contains(letter) && fit < MoodCatalog.GoodFit)
            {
                mistakes.Add($"missing {movie.Name} ({fit:0.00})");
            }

            if (!expected.Contains(letter, StringComparison.OrdinalIgnoreCase) && fit >= MoodCatalog.GoodFit)
            {
                mistakes.Add($"unexpected {movie.Name} ({fit:0.00})");
            }
        }

        Assert.True(mistakes.Count == 0, string.Join(Environment.NewLine, mistakes));
    }

    [Fact]
    public void The_language_of_the_library_changes_nothing()
    {
        foreach (var (english, french) in Films(french: false).Zip(Films(french: true)))
        {
            Assert.All(Enum.GetValues<Mood>(), mood => Assert.Equal(MoodCatalog.GetFit(mood, english.Movie), MoodCatalog.GetFit(mood, french.Movie)));
        }
    }

    [Theory]
    [MemberData(nameof(Moods))]
    public void Hundreds_of_draws_never_miss_the_mood_and_stay_varied(Mood mood, char letter)
    {
        var films = Films(french: true).ToList();
        var expected = films.ToDictionary(film => film.Movie.Name, film => film.Expected);
        var selector = new MovieSelectorService(Repository([.. films.Select(film => film.Movie)]), new SuggestionHistory(), Settings());
        var user = Guid.NewGuid();

        var drawn = Enumerable.Range(0, 300).SelectMany(_ => selector.Draw(user, new() { Mood = mood }, 3)).ToList();
        var counts = drawn.CountBy(movie => movie.Name).OrderByDescending(pair => pair.Value).ToList();
        output.WriteLine($"{mood}: {string.Join(", ", counts.Select(pair => $"{pair.Key} {pair.Value}"))}");

        Assert.All(drawn, movie => Assert.Contains(letter.ToString(), expected[movie.Name], StringComparison.OrdinalIgnoreCase));
        Assert.All(drawn, movie => Assert.Empty(movie.Differences));
        Assert.True(counts.Count >= 12, "Not varied enough");
        Assert.True(counts[0].Value <= drawn.Count / 5, "One movie comes out too often");
    }

    [Fact]
    public void Better_movies_come_out_more_often()
    {
        var movies = Enumerable.Range(0, 40).Select(i => Movie($"{(i % 2 == 0 ? "Good" : "Bad")} {i}", rating: i % 2 == 0 ? 8 : 4.5, genres: "Comedy")).ToArray();
        var selector = new MovieSelectorService(Repository(movies), new SuggestionHistory(), Settings());

        var good = Enumerable.Range(0, 500).Count(_ => selector.Draw(Guid.NewGuid(), new() { Mood = Mood.Unwind }, 1)[0].Name.StartsWith("Good", StringComparison.Ordinal));

        Assert.InRange(good, 400, 499);
    }

    [Fact]
    public void One_saga_does_not_take_all_the_places()
    {
        var saga = Enumerable.Range(1, 8).Select(i => Movie($"Space {i}", rating: 9, genres: "Science Fiction") with { Saga = "Space" });
        var selector = new MovieSelectorService(
            Repository([.. saga, Movie("Other 1", genres: "Science Fiction"), Movie("Other 2", genres: "Science Fiction")]), new SuggestionHistory(), Settings());

        Assert.Equal(2, selector.Draw(Guid.NewGuid(), new() { Mood = Mood.Spectacle }, 3).Count(movie => movie.Saga is null));
    }

    [Fact]
    public void When_nothing_suits_the_mood_the_nearest_movie_comes_first()
    {
        var selector = new MovieSelectorService(
            Repository(
                Movie("Old cartoon", year: 1940, rating: 9, genres: ["Animation", "Family", "Fantasy"]),
                Movie("Action comedy", rating: 6, genres: ["Action", "Comedy", "Crime"])),
            new SuggestionHistory(),
            Settings());

        var result = selector.Draw(Guid.NewGuid(), new() { Mood = Mood.Spectacle }, 2);

        Assert.Equal(["Action comedy", "Old cartoon"], result.Select(movie => movie.Name));
        Assert.All(result, movie => Assert.Equal([Difference.Genres], movie.Differences));
    }

    private static IEnumerable<(MovieCandidate Movie, string Expected)> Films(bool french)
        => Library.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(line =>
        {
            var parts = line.Split('|');
            var genres = parts[4].Split(',').Select(genre => french ? _french.GetValueOrDefault(genre, genre) : genre);
            return (
                Movie(
                    parts[0],
                    int.Parse(parts[3], CultureInfo.InvariantCulture),
                    year: int.Parse(parts[1], CultureInfo.InvariantCulture),
                    rating: double.Parse(parts[2], CultureInfo.InvariantCulture),
                    genres: [.. genres]),
                parts[5]);
        });
}
