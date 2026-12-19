using System;
using System.Linq;
using Jellyfin.Plugin.Keskonsregarde.Configuration;
using Jellyfin.Plugin.Keskonsregarde.Core;
using Jellyfin.Plugin.Keskonsregarde.Security;
using Jellyfin.Plugin.Keskonsregarde.Services;
using Xunit;

namespace Jellyfin.Plugin.Keskonsregarde.Tests;

public class ValidationTests
{
    public static TheoryData<SelectionCriteria> InvalidCriteria =>
    [
        new SelectionCriteria { WatchStatus = (WatchStatus)42 },
        new SelectionCriteria { Duration = (DurationFilter)(-1) },
        new SelectionCriteria { Mood = (Mood)99 },
        new SelectionCriteria { MinYear = 1 },
        new SelectionCriteria { MaxYear = 99999 },
        new SelectionCriteria { MinYear = 2000, MaxYear = 1990 },
        new SelectionCriteria { MinCommunityRating = -0.1 },
        new SelectionCriteria { MinCommunityRating = 10.1 },
        new SelectionCriteria { MinCommunityRating = double.NaN },
        new SelectionCriteria { Genres = [" "] },
        new SelectionCriteria { Genres = [null!] },
        new SelectionCriteria { Genres = ["Drama\r\nInjected: header"] },
        new SelectionCriteria { Genres = [new string('a', 65)] },
        new SelectionCriteria { Genres = [.. Enumerable.Repeat("Drama", 21)] }
    ];

    [Theory]
    [MemberData(nameof(InvalidCriteria))]
    public void Rejects_invalid_criteria(SelectionCriteria criteria) => Assert.NotEmpty(InputRules.Validate(criteria));

    [Fact]
    public void Accepts_valid_criteria()
        => Assert.Empty(InputRules.Validate(new SelectionCriteria
        {
            Mood = Mood.Think,
            Genres = ["Comédie"],
            MinYear = 1990,
            MaxYear = 1990,
            MinCommunityRating = 10
        }));

    [Theory]
    [InlineData("/media/dummies/🎲 Tirage.mp4", true)]
    [InlineData(@"D:\Videos\tirage.MKV", true)]
    [InlineData(@"\\nas\videos\tirage.mp4", true)]
    [InlineData("/media/a..b.mp4", true)]
    [InlineData("/media/../etc/secret.mp4", false)]
    [InlineData(@"C:\media\..\secret.mp4", false)]
    [InlineData("/media/./a.mp4", false)]
    [InlineData("media/a.mp4", false)]
    [InlineData("C:a.mp4", false)]
    [InlineData("/etc/passwd", false)]
    [InlineData("/media/a.mp4\0.txt", false)]
    [InlineData("/media/a\n.mp4", false)]
    [InlineData("https://example.org/a.mp4", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Checks_trigger_paths(string? path, bool expected) => Assert.Equal(expected, InputRules.IsSafeVideoPath(path));

    [Fact]
    public void Default_configuration_is_valid() => Assert.Empty(ConfigurationMapper.Validate(new PluginConfiguration()));

    [Fact]
    public void Rejects_an_invalid_configuration()
    {
        var duplicate = Profile();
        Assert.NotEmpty(ConfigurationMapper.Validate(new PluginConfiguration { CooldownSeconds = 2 }));
        Assert.NotEmpty(ConfigurationMapper.Validate(new PluginConfiguration { PlayDelayMs = -1 }));
        Assert.NotEmpty(ConfigurationMapper.Validate(new PluginConfiguration { TvMessageTemplate = new string('a', 201) }));
        Assert.NotEmpty(ConfigurationMapper.Validate(new PluginConfiguration { Profiles = [Profile(path: "/a/../b.mp4")] }));
        Assert.NotEmpty(ConfigurationMapper.Validate(new PluginConfiguration { Profiles = [new() { Name = "No identifier" }] }));
        Assert.NotEmpty(ConfigurationMapper.Validate(new PluginConfiguration { Profiles = [duplicate, duplicate] }));
    }

    [Fact]
    public void Settings_edited_by_hand_stay_within_bounds()
    {
        var settings = ConfigurationMapper.ToSettings(new PluginConfiguration
        {
            CooldownSeconds = 0,
            PlayDelayMs = int.MaxValue,
            Profiles = [Profile(), Profile(path: "../../evil.mp4")]
        }, "/data");

        Assert.Equal(TimeSpan.FromSeconds(3), settings.Cooldown);
        Assert.Equal(TimeSpan.FromSeconds(10), settings.PlayDelay);
        Assert.Equal("/media/a.mp4", Assert.Single(settings.Profiles).VideoPath);
    }

    [Theory]
    [InlineData("Sci-Fi", "sci fi")]
    [InlineData("Épouvante-Horreur", "EPOUVANTE HORREUR")]
    public void Genre_comparison_ignores_case_accents_and_punctuation(string left, string right)
        => Assert.Equal(MoodCatalog.Normalize(left), MoodCatalog.Normalize(right));

    private static TriggerProfileConfiguration Profile(string path = "/media/a.mp4") => new() { Id = Guid.NewGuid(), Name = "Profile", VideoPath = path };
}
