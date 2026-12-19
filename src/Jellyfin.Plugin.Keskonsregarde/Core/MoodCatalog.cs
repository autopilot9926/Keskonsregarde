using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Jellyfin.Plugin.Keskonsregarde.Core;

/// <summary>Maps moods to genres and compares genre names.</summary>
public static class MoodCatalog
{
    private static readonly char[] _separators = ['&', '/', ',', ';', '|'];

    // Genres are written in the metadata language of each library: English, French, German, Spanish, Italian,
    // Portuguese and Dutch are covered. Case, accents and punctuation do not matter.
    private static readonly string[] _comedy = ["Comedy", "Comédie", "Komödie", "Comedia", "Commedia", "Komedie"];
    private static readonly string[] _animation = ["Animation", "Animación", "Animazione", "Animação", "Animatie"];
    private static readonly string[] _adventure = ["Adventure", "Aventure", "Abenteuer", "Aventura", "Avventura", "Avontuur"];
    private static readonly string[] _horror = ["Horror", "Horreur", "Épouvante", "Épouvante-Horreur", "Terror", "Orrore"];
    private static readonly string[] _thriller = ["Thriller", "Suspense"];
    private static readonly string[] _war = ["War", "Guerre", "Krieg", "Kriegsfilm", "Guerra", "Bélica", "Oorlog"];
    private static readonly string[] _family = ["Family", "Familial", "Familie", "Familia", "Famiglia", "Família", "Children", "Enfants"];

    private static readonly string[] _scienceFiction =
        ["Sci-Fi", "Science Fiction", "SF", "Ciencia ficción", "Fantascienza", "Ficção científica", "Sciencefiction"];

    private static readonly string[] _fantasy = ["Fantasy", "Fantastique", "Fantaisie", "Fantasía"];
    private static readonly string[] _action = ["Action", "Acción", "Azione", "Ação", "Actie"];
    private static readonly string[] _drama = ["Drama", "Drame", "Dramma"];
    private static readonly string[] _mystery = ["Mystery", "Mystère", "Misterio", "Mistero", "Mysterie"];

    private static readonly string[] _documentary =
        ["Documentary", "Documentaire", "Dokumentarfilm", "Dokumentation", "Documental", "Documentario"];

    private static readonly Dictionary<Mood, HashSet<string>> _accepted = new()
    {
        [Mood.Unwind] = ToSet([.. _comedy, .. _animation, .. _adventure]),
        [Mood.Thrill] = ToSet([.. _horror, .. _thriller]),
        [Mood.Spectacle] = ToSet([.. _scienceFiction, .. _fantasy, .. _action]),
        [Mood.Think] = ToSet([.. _drama, .. _mystery, .. _documentary])
    };

    private static readonly Dictionary<Mood, HashSet<string>> _unexpected = new()
    {
        [Mood.Unwind] = ToSet([.. _horror, .. _thriller, .. _war]),
        [Mood.Thrill] = ToSet([.. _comedy, .. _animation, .. _family])
    };

    private static readonly HashSet<string> _none = [];

    /// <summary>Gets the normalized genre names accepted by some criteria.</summary>
    /// <param name="criteria">The criteria.</param>
    /// <returns>The accepted names, or an empty set when any genre will do.</returns>
    public static IReadOnlySet<string> GetAcceptedGenres(SelectionCriteria criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        return criteria.Genres.Count > 0
            ? criteria.Genres.SelectMany(Split).ToHashSet(StringComparer.Ordinal)
            : _accepted.GetValueOrDefault(criteria.Mood, _none);
    }

    /// <summary>Gets the normalized genre names that make a movie less typical of the mood.</summary>
    /// <param name="criteria">The criteria.</param>
    /// <returns>The names; empty when the genres were chosen explicitly.</returns>
    public static IReadOnlySet<string> GetUnexpectedGenres(SelectionCriteria criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        return criteria.Genres.Count > 0 ? _none : _unexpected.GetValueOrDefault(criteria.Mood, _none);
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

    private static HashSet<string> ToSet(IEnumerable<string> genres)
        => genres.Select(Normalize).ToHashSet(StringComparer.Ordinal);
}
