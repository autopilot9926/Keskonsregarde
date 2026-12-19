using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Keskonsregarde.Core;
using Jellyfin.Plugin.Keskonsregarde.Security;
using Jellyfin.Plugin.Keskonsregarde.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;
using static Jellyfin.Plugin.Keskonsregarde.Tests.TestData;

namespace Jellyfin.Plugin.Keskonsregarde.Tests;

public sealed class DummyVideoTriggerServiceTests : IDisposable
{
    private static readonly Guid _videoId = Guid.NewGuid();
    private static readonly MovieCandidate _movie = Movie("Alien", year: 1979);

    private static readonly TriggerProfile _profile = new()
    {
        Name = "Quick evening",
        Enabled = true,
        ItemId = _videoId,
        Criteria = new SelectionCriteria { Duration = DurationFilter.Medium }
    };

    private readonly PlaybackStarted _playback = new("tv", Guid.NewGuid(), _videoId, "/media/dummies/quick.mp4", true);
    private readonly ISessionController _sessions = Substitute.For<ISessionController>();
    private readonly FakeTimeProvider _clock = new();
    private readonly CancellationTokenSource _cancellation = new();

    public void Dispose() => _cancellation.Dispose();

    [Fact]
    public async Task Plays_a_movie_and_announces_it()
    {
        using var service = Service(Settings(_profile));

        await Run(service, _playback);

        await _sessions.Received(1).ShowMessageAsync("tv", "Alien (1979)", Arg.Any<CancellationToken>());
        await _sessions.Received(1).PlayNowAsync("tv", _movie.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Waits_for_the_configured_delay()
    {
        using var service = Service(Settings(_profile));
        var task = service.HandleAsync(_playback, _cancellation.Token);

        _clock.Advance(TimeSpan.FromMilliseconds(1499));
        await AssertNothingPlayed();

        _clock.Advance(TimeSpan.FromMilliseconds(1));
        await task;
        await _sessions.ReceivedWithAnyArgs(1).PlayNowAsync(default!, default, default);
    }

    [Fact]
    public async Task Ignores_repeated_starts_during_the_cooldown()
    {
        var settings = Settings(new PluginSettings { TriggersEnabled = true, Profiles = [_profile], PlayDelay = TimeSpan.Zero, Cooldown = TimeSpan.FromSeconds(3) });
        using var service = Service(settings);

        await Run(service, _playback);
        await Run(service, _playback);
        await _sessions.ReceivedWithAnyArgs(1).PlayNowAsync(default!, default, default);

        await Run(service, _playback with { SessionId = "other tv" });
        await _sessions.ReceivedWithAnyArgs(2).PlayNowAsync(default!, default, default);

        _clock.Advance(TimeSpan.FromSeconds(3));
        await Run(service, _playback);
        await _sessions.ReceivedWithAnyArgs(3).PlayNowAsync(default!, default, default);
    }

    [Fact]
    public async Task Ignores_ordinary_videos()
    {
        using var service = Service(Settings(_profile));
        await Run(service, _playback with { ItemId = Guid.NewGuid(), ItemPath = "/media/movies/a.mkv" });
        await AssertNothingPlayed();
    }

    [Fact]
    public async Task Ignores_disabled_profiles()
    {
        using var service = Service(Settings(_profile with { Enabled = false }));
        await Run(service, _playback);
        await AssertNothingPlayed();
    }

    [Fact]
    public async Task Ignores_everything_when_triggers_are_disabled()
    {
        using var service = Service(Settings(new PluginSettings { TriggersEnabled = false, Profiles = [_profile] }));
        await Run(service, _playback);
        await AssertNothingPlayed();
    }

    [Fact]
    public async Task Ignores_sessions_without_user_or_remote_control()
    {
        using var service = Service(Settings(_profile));
        await Run(service, _playback with { UserId = Guid.Empty });
        await Run(service, _playback with { SupportsRemoteControl = false });
        await AssertNothingPlayed();
    }

    [Fact]
    public async Task Does_not_play_a_movie_the_user_may_not_play()
    {
        var repository = Repository(_movie);
        repository.CanUserPlay(_playback.UserId, _movie.Id).Returns(false);

        using var service = Service(Settings(_profile), repository);
        await Run(service, _playback);
        await AssertNothingPlayed();
    }

    [Fact]
    public async Task Does_not_interrupt_something_else_started_meanwhile()
    {
        _sessions.GetNowPlayingItemId("tv").Returns(Guid.NewGuid());

        using var service = Service(Settings(_profile));
        await Run(service, _playback);
        await AssertNothingPlayed();
    }

    [Fact]
    public async Task Explains_when_no_movie_matches()
    {
        var settings = Settings(new PluginSettings { TriggersEnabled = true, Profiles = [_profile], NoMatchMessage = "Nothing found" });
        using var service = Service(settings, Repository());

        await Run(service, _playback);

        await AssertNothingPlayed();
        await _sessions.Received(1).ShowMessageAsync("tv", "Nothing found", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Still_plays_when_the_message_is_refused()
    {
        _sessions.ShowMessageAsync(default!, default!, default).ThrowsAsyncForAnyArgs(new InvalidOperationException());

        using var service = Service(Settings(_profile));
        await Run(service, _playback);
        await _sessions.ReceivedWithAnyArgs(1).PlayNowAsync(default!, default, default);
    }

    [Fact]
    public async Task Survives_a_device_that_refuses_the_command()
    {
        _sessions.PlayNowAsync(default!, default, default).ThrowsAsyncForAnyArgs(new InvalidOperationException());

        using var service = Service(Settings(_profile));
        await Run(service, _playback);
    }

    [Fact]
    public async Task Stopping_unsubscribes_and_cancels_the_pending_draw()
    {
        var subscription = Substitute.For<IDisposable>();
        Action<PlaybackStarted>? raise = null;
        _sessions.SubscribePlaybackStarted(Arg.Do<Action<PlaybackStarted>>(handler => raise = handler)).Returns(subscription);

        using var service = Service(Settings(_profile));
        await service.StartAsync(CancellationToken.None);
        raise!(_playback);
        await service.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));
        _clock.Advance(TimeSpan.FromMinutes(1));

        subscription.Received(1).Dispose();
        await AssertNothingPlayed();
    }

    private DummyVideoTriggerService Service(ISettingsProvider settings, IMediaRepository? repository = null)
    {
        repository ??= Repository(_movie);
        var selector = new MovieSelectorService(repository, new SuggestionHistory(), settings);
        return new(_sessions, repository, selector, settings, new CooldownTracker(_clock), _clock, NullLogger<DummyVideoTriggerService>.Instance);
    }

    private async Task Run(DummyVideoTriggerService service, PlaybackStarted playback)
    {
        var task = service.HandleAsync(playback, _cancellation.Token);
        if (!task.IsCompleted)
        {
            _clock.Advance(TimeSpan.FromMilliseconds(1500));
        }

        await task;
    }

    private Task AssertNothingPlayed() => _sessions.DidNotReceiveWithAnyArgs().PlayNowAsync(default!, default, default);
}
