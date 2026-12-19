using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Jellyfin.Plugin.Keskonsregarde.Core;

/// <summary>The genres the selection engine understands, whatever the language of the library.</summary>
public enum Genre
{
#pragma warning disable CS1591, SA1602 // The names speak for themselves.
    Action,
    Adventure,
    Animation,
    Comedy,
    Crime,
    Documentary,
    Drama,
    Family,
    Fantasy,
    History,
    Horror,
    Music,
    Mystery,
    Romance,
    ScienceFiction,
    Thriller,
    War,
    Western
#pragma warning restore CS1591, SA1602
}

/// <summary>Measures how well a movie suits a mood, and compares genre names.</summary>
public static class MoodCatalog
{
    /// <summary>From this fit on, a movie suits the mood.</summary>
    public const double GoodFit = 0.5;

    private static readonly char[] _separators = ['&', '/', ',', ';', '|'];

    // Genres are written in the metadata language of each library: English, French, German, Spanish, Italian,
    // Portuguese and Dutch are covered. Case, accents and punctuation do not matter.
    private static readonly Dictionary<string, Genre> _names = ToLookup(new()
    {
        [Genre.Action] = ["Action", "Acción", "Azione", "Ação", "Actie"],
        [Genre.Adventure] = ["Adventure", "Aventure", "Abenteuer", "Aventura", "Avventura", "Avontuur"],
        [Genre.Animation] = ["Animation", "Animación", "Animazione", "Animação", "Animatie", "Anime", "Dessin animé", "Zeichentrick"],
        [Genre.Comedy] = ["Comedy", "Comédie", "Komödie", "Comedia", "Commedia", "Komedie", "Humour"],
        [Genre.Crime] = ["Crime", "Policier", "Krimi", "Crimen", "Misdaad", "Gangster"],
        [Genre.Documentary] = ["Documentary", "Documentaire", "Dokumentarfilm", "Dokumentation", "Documental", "Documentario"],
        [Genre.Drama] = ["Drama", "Drame", "Dramma", "Biography", "Biographie", "Biopic"],
        [Genre.Family] = ["Family", "Familial", "Famille", "Familie", "Familienfilm", "Familia", "Famiglia", "Família", "Children", "Kids", "Enfants", "Jeunesse"],
        [Genre.Fantasy] = ["Fantasy", "Fantastique", "Fantaisie", "Fantasía", "Fantasia"],
        [Genre.History] = ["History", "Histoire", "Historique", "Historie", "Historia", "Historisch", "Storia", "História", "Geschichte"],
        [Genre.Horror] = ["Horror", "Horreur", "Épouvante", "Épouvante-Horreur", "Terror", "Orrore"],
        [Genre.Music] = ["Music", "Musique", "Musik", "Música", "Musica", "Muziek", "Musical", "Comédie musicale"],
        [Genre.Mystery] = ["Mystery", "Mystère", "Misterio", "Mistero", "Mistério", "Mysterie"],
        [Genre.Romance] = ["Romance", "Romantique", "Liebesfilm", "Romantik", "Romantiek", "Romantisch"],
        [Genre.ScienceFiction] =
            ["Sci-Fi", "Science Fiction", "SF", "Ciencia ficción", "Fantascienza", "Ficção científica", "Sciencefiction"],
        [Genre.Thriller] = ["Thriller", "Suspense", "Suspenso"],
        [Genre.War] = ["War", "Guerre", "Krieg", "Kriegsfilm", "Guerra", "Bélica", "Bélico", "Oorlog"],
        [Genre.Western] = ["Western", "Faroeste"]
    });

    // What each genre brings to a mood, or takes away from it. One genre is never enough to decide: "Fantasy" is
    // shared by The Lord of the Rings and by Snow White, and only the other genres tell them apart.
    private static readonly Dictionary<Mood, Dictionary<Genre, double>> _weights = new()
    {
        [Mood.Unwind] = new()
        {
            [Genre.Comedy] = 1, [Genre.Animation] = 0.75, [Genre.Family] = 0.65, [Genre.Adventure] = 0.5, [Genre.Music] = 0.45,
            [Genre.Romance] = 0.4, [Genre.Fantasy] = 0.35, [Genre.Action] = 0.3,
            [Genre.Western] = -0.1, [Genre.ScienceFiction] = -0.15, [Genre.Mystery] = -0.2, [Genre.Crime] = -0.25, [Genre.History] = -0.3, [Genre.Drama] = -0.35,
            [Genre.Thriller] = -0.45, [Genre.War] = -0.5, [Genre.Horror] = -0.8, [Genre.Documentary] = -0.9
        },
        [Mood.Thrill] = new()
        {
            [Genre.Horror] = 1, [Genre.Thriller] = 0.85, [Genre.Mystery] = 0.4, [Genre.Crime] = 0.35, [Genre.ScienceFiction] = 0.1,
            [Genre.Action] = -0.1, [Genre.Drama] = -0.1, [Genre.Fantasy] = -0.1, [Genre.Adventure] = -0.2, [Genre.History] = -0.2,
            [Genre.Romance] = -0.3, [Genre.Comedy] = -0.5, [Genre.Music] = -0.5, [Genre.Animation] = -0.6, [Genre.Family] = -0.8,
            [Genre.Documentary] = -0.9
        },
        [Mood.Spectacle] = new()
        {
            [Genre.ScienceFiction] = 0.85, [Genre.Action] = 0.85, [Genre.Fantasy] = 0.75, [Genre.Adventure] = 0.6, [Genre.War] = 0.5,
            [Genre.Mystery] = -0.05, [Genre.Crime] = -0.1, [Genre.Drama] = -0.1, [Genre.Horror] = -0.15, [Genre.Animation] = -0.3,
            [Genre.Comedy] = -0.3, [Genre.Family] = -0.4, [Genre.Music] = -0.4, [Genre.Romance] = -0.4, [Genre.Documentary] = -1
        },
        [Mood.Think] = new()
        {
            [Genre.Documentary] = 0.85, [Genre.Drama] = 0.75, [Genre.Mystery] = 0.6, [Genre.History] = 0.5, [Genre.War] = 0.35,
            [Genre.Crime] = 0.25, [Genre.ScienceFiction] = 0.2,
            [Genre.Music] = -0.1, [Genre.Adventure] = -0.15, [Genre.Animation] = -0.15, [Genre.Fantasy] = -0.15, [Genre.Romance] = -0.15,
            [Genre.Comedy] = -0.2, [Genre.Action] = -0.35, [Genre.Family] = -0.4, [Genre.Horror] = -0.5
        }
    };

    /// <summary>Measures how well a movie suits a mood.</summary>
    /// <param name="mood">The mood.</param>
    /// <param name="movie">The movie.</param>
    /// <returns>From 0 (not at all) to 1 (perfectly), or null when its genres are missing or unknown.</returns>
    public static double? GetFit(Mood mood, MovieCandidate movie)
    {
        ArgumentNullException.ThrowIfNull(movie);
        if (!_weights.TryGetValue(mood, out var weights))
        {
            return 1;
        }

        var genres = movie.Genres.SelectMany(Recognize).ToHashSet();
        if (genres.Count == 0)
        {
            return null;
        }

        var values = genres.Select(genre => weights.GetValueOrDefault(genre)).OrderDescending().ToArray();

        // The best genre decides, the next two confirm, and everything that clashes counts.
        var fit = Math.Max(0, values[0])
            + (values.Length > 1 ? 0.25 * Math.Max(0, values[1]) : 0)
            + (values.Length > 2 ? 0.1 * Math.Max(0, values[2]) : 0)
            + values.Where(value => value < 0).Sum();

        if (mood == Mood.Spectacle && fit > 0)
        {
            fit += GetVisualBonus(movie);
        }

        return Math.Clamp(fit, 0, 1);
    }

    /// <summary>Recognizes the genres in a name, which may combine several: "Action &amp; Adventure".</summary>
    /// <param name="name">The name, as found in the library.</param>
    /// <returns>The genres; empty when none is known.</returns>
    public static IEnumerable<Genre> Recognize(string name)
    {
        foreach (var part in Split(name))
        {
            if (_names.TryGetValue(part, out var genre))
            {
                yield return genre;
            }
        }
    }

    /// <summary>Separates and normalizes combined genres such as "Action &amp; Adventure".</summary>
    /// <param name="genre">The genre, as found in the library.</param>
    /// <returns>The comparison keys.</returns>
    public static IEnumerable<string> Split(string genre)
    {
        ArgumentNullException.ThrowIfNull(genre);
        return genre.Split(_separators).Select(Normalize).Where(name => name.Length > 0);
    }

    /// <summary>Removes case, accents, spaces and punctuation, so that "Sci-Fi" equals "sci fi".</summary>
    /// <param name="genre">The genre name.</param>
    /// <returns>The comparison key.</returns>
    public static string Normalize(string genre)
    {
        ArgumentNullException.ThrowIfNull(genre);

        var builder = new StringBuilder(genre.Length);
        foreach (var c in genre.Normalize(NormalizationForm.FormD))
        {
            // Accents are separate, non-letter characters in this form.
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(char.ToLower(c, CultureInfo.InvariantCulture));
            }
        }

        return builder.ToString();
    }

    // Visual effects age. The great classics still pass: they have nothing against them but their year.
    private static double GetVisualBonus(MovieCandidate movie)
    {
        var era = movie.Year switch
        {
            null => 0,
            < 1970 => -0.4,
            < 1982 => -0.3,
            < 1993 => -0.15,
            < 2000 => -0.05,
            < 2009 => 0,
            _ => 0.1
        };

        return movie.Is4K ? era + 0.1 : era;
    }

    private static Dictionary<string, Genre> ToLookup(Dictionary<Genre, string[]> names)
        => names.SelectMany(pair => pair.Value.Select(name => (Key: Normalize(name), pair.Key)))
            .DistinctBy(pair => pair.Item1)
            .ToDictionary(pair => pair.Item1, pair => pair.Item2, StringComparer.Ordinal);
}
