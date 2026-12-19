using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Keskonsregarde.Core;
using Jellyfin.Plugin.Keskonsregarde.Infrastructure;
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

    private readonly PlaybackStarted _playback = new("tv", Guid.NewGuid(), _videoId, "/media/dummies/quick.mp4", "Jellyfin Web");
    private readonly ISessionController _sessions = Substitute.For<ISessionController>();
    private readonly FakeTimeProvider _clock = new();
    private readonly CancellationTokenSource _cancellation = new();

    // What the device plays: the video, until something stops or replaces it.
    private Guid? _nowPlaying = _videoId;

    public DummyVideoTriggerServiceTests()
    {
        _sessions.GetNowPlayingItemId(Arg.Any<string>()).Returns(_ => _nowPlaying);
        _sessions.FindControllable(Arg.Any<string>()).Returns(call => call.Arg<string>());
        _sessions.StopAsync(default!, default).ReturnsForAnyArgs(_ => { _nowPlaying = null; return Task.CompletedTask; });
        _sessions.PlayNowAsync(default!, default, default).ReturnsForAnyArgs(call => { _nowPlaying = call.Arg<Guid>(); return Task.CompletedTask; });
    }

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
        _nowPlaying = _videoId;
        await Run(service, _playback);
        await _sessions.ReceivedWithAnyArgs(1).PlayNowAsync(default!, default, default);

        _nowPlaying = _videoId;
        await Run(service, _playback with { SessionId = "other tv" });
        await _sessions.ReceivedWithAnyArgs(2).PlayNowAsync(default!, default, default);

        _clock.Advance(TimeSpan.FromSeconds(3));
        _nowPlaying = _videoId;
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
        _sessions.FindControllable("deaf").Returns((string?)null);
        using var service = Service(Settings(_profile));
        await Run(service, _playback with { UserId = Guid.Empty });
        await Run(service, _playback with { SessionId = "deaf" });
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
        _nowPlaying = Guid.NewGuid();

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

    [Theory]
    [InlineData("Jellyfin Android TV")]
    [InlineData("Jellyfin Android")]
    public async Task Android_apps_close_the_video_before_they_get_the_movie(string client)
    {
        var app = new AndroidPlayer();
        app.Attach(_sessions, _clock);

        using var service = Service(Settings(_profile));
        await Run(service, _playback with { Client = client });

        Assert.Equal(_movie.Id, app.Playing);
        Assert.Equal(1, app.Openings);
    }

    [Fact]
    public async Task The_simulated_android_player_has_the_defect_of_the_real_one()
    {
        var app = new AndroidPlayer();
        app.Attach(_sessions, _clock);

        await _sessions.PlayNowAsync("tv", _movie.Id, CancellationToken.None);
        _clock.Advance(TimeSpan.FromSeconds(1));

        Assert.Null(app.Playing);
    }

    [Fact]
    public async Task Commands_go_to_the_session_that_listens()
    {
        _sessions.FindControllable("player").Returns("interface");

        using var service = Service(Settings(_profile));
        await Run(service, _playback with { SessionId = "player", Client = "Jellyfin Android" });

        await _sessions.Received(1).StopAsync("interface", Arg.Any<CancellationToken>());
        await _sessions.Received(1).ShowMessageAsync("interface", "Alien (1979)", Arg.Any<CancellationToken>());
        await _sessions.Received(1).PlayNowAsync("interface", _movie.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Other_apps_are_not_stopped_when_they_obey()
    {
        using var service = Service(Settings(_profile));
        await Run(service, _playback);

        await _sessions.DidNotReceiveWithAnyArgs().StopAsync(default!, default);
        await _sessions.ReceivedWithAnyArgs(1).PlayNowAsync(default!, default, default);
    }

    [Fact]
    public async Task An_unknown_app_that_keeps_playing_the_video_is_stopped_then_gets_the_movie_again()
    {
        var stopped = false;
        _sessions.StopAsync(default!, default).ReturnsForAnyArgs(_ => { stopped = true; _nowPlaying = null; return Task.CompletedTask; });
        _sessions.PlayNowAsync(default!, default, default).ReturnsForAnyArgs(call =>
        {
            _nowPlaying = stopped ? call.Arg<Guid>() : _nowPlaying;
            return Task.CompletedTask;
        });
        _nowPlaying = _videoId;
        stopped = false;

        using var service = Service(Settings(_profile));
        await Run(service, _playback with { Client = "Some app" });

        Assert.Equal(_movie.Id, _nowPlaying);
        await _sessions.ReceivedWithAnyArgs(2).PlayNowAsync(default!, default, default);
    }

    [Fact]
    public async Task A_device_that_does_not_confirm_the_stop_still_gets_the_movie()
    {
        _sessions.StopAsync(default!, default).ReturnsForAnyArgs(Task.CompletedTask);
        _nowPlaying = _videoId;

        using var service = Service(Settings(_profile));
        await Run(service, _playback with { Client = "Jellyfin Android TV" });

        await _sessions.ReceivedWithAnyArgs(1).PlayNowAsync(default!, default, default);
    }

    [Theory]
    [InlineData("Jellyfin for Android TV", 51)]
    [InlineData("Jellyfin for Android TV", 110)]
    [InlineData("Google Cast", 51)]
    public async Task Waits_for_a_device_that_lost_its_connection(string client, int seconds)
    {
        var back = _clock.GetUtcNow().AddSeconds(seconds);
        _sessions.FindControllable(Arg.Any<string>()).Returns(call => _clock.GetUtcNow() >= back ? call.Arg<string>() : null);

        using var service = Service(Settings(_profile));
        await Run(service, _playback with { Client = client });

        await _sessions.Received(1).PlayNowAsync("tv", _movie.Id, Arg.Any<CancellationToken>());
        Assert.Equal(_movie.Id, _nowPlaying);
    }

    [Fact]
    public async Task Waits_while_the_server_has_forgotten_the_video()
    {
        // The session is created again when the connection comes back, and only knows the video at the next report.
        var known = _clock.GetUtcNow().AddSeconds(12);
        _sessions.GetNowPlayingItemId(Arg.Any<string>()).Returns(_ => _clock.GetUtcNow() >= known ? _nowPlaying : null);

        using var service = Service(Settings(_profile));
        await Run(service, _playback);

        await _sessions.ReceivedWithAnyArgs(1).PlayNowAsync(default!, default, default);
    }

    [Fact]
    public async Task A_video_closed_by_the_user_starts_nothing_and_can_be_started_again_at_once()
    {
        _nowPlaying = null;
        using var service = Service(Settings(new PluginSettings { TriggersEnabled = true, Profiles = [_profile], Cooldown = TimeSpan.FromHours(1) }));
        await Run(service, _playback);
        await AssertNothingPlayed();

        _nowPlaying = _videoId;
        await Run(service, _playback);
        await _sessions.ReceivedWithAnyArgs(1).PlayNowAsync(default!, default, default);
    }

    [Fact]
    public async Task Two_starts_while_waiting_give_one_movie()
    {
        var back = _clock.GetUtcNow().AddSeconds(30);
        _sessions.FindControllable(Arg.Any<string>()).Returns(call => _clock.GetUtcNow() >= back ? call.Arg<string>() : null);

        using var service = Service(Settings(_profile));
        var first = service.HandleAsync(_playback, _cancellation.Token);
        _clock.Advance(TimeSpan.FromSeconds(10));
        await Run(service, _playback);
        for (var i = 0; i < 4000 && !first.IsCompleted; i++)
        {
            _clock.Advance(TimeSpan.FromMilliseconds(i < 400 ? 50 : 250));
            await Task.WhenAny(first, Task.Delay(1));
        }

        await first;
        await _sessions.ReceivedWithAnyArgs(1).PlayNowAsync(default!, default, default);
    }

    [Fact]
    public async Task A_video_that_the_app_opens_again_after_the_stop_is_stopped_again()
    {
        var stops = 0;
        ITimer? reopening = null;
        _sessions.StopAsync(default!, default).ReturnsForAnyArgs(call =>
        {
            _nowPlaying = null;
            if (++stops == 1)
            {
                reopening = _clock.CreateTimer(state => _nowPlaying = _videoId, null, TimeSpan.FromMilliseconds(600), Timeout.InfiniteTimeSpan);
            }

            return Task.CompletedTask;
        });
        _nowPlaying = _videoId;
        stops = 0;

        using var service = Service(Settings(_profile));
        await Run(service, _playback with { Client = "Jellyfin for Android TV" });

        Assert.NotNull(reopening);
        Assert.Equal(2, stops);
        Assert.Equal(_movie.Id, _nowPlaying);
    }

    [Fact]
    public async Task A_connection_lost_during_the_stop_does_not_lose_the_movie()
    {
        var back = DateTimeOffset.MinValue;
        _sessions.StopAsync(default!, default).ReturnsForAnyArgs(_ => { _nowPlaying = null; back = _clock.GetUtcNow().AddSeconds(8); return Task.CompletedTask; });
        _nowPlaying = _videoId;
        back = DateTimeOffset.MinValue;
        _sessions.FindControllable(Arg.Any<string>()).Returns(call => _clock.GetUtcNow() >= back ? call.Arg<string>() : null);
        DateTimeOffset? played = null;
        _sessions.PlayNowAsync(default!, default, default).ReturnsForAnyArgs(_ => { played = _clock.GetUtcNow(); return Task.CompletedTask; });
        _nowPlaying = _videoId;
        played = null;

        using var service = Service(Settings(_profile));
        await Run(service, _playback with { Client = "Jellyfin for Android TV" });

        Assert.True(played >= back);
    }

    [Theory]
    [InlineData("0123456789abcdef", "0123456789abcdef", true)]
    [InlineData("0123456789abcdef", "0123456789abcdef6e1f3a52-0000-0000-0000-000000000000", true)]
    [InlineData("0123456789abcdef", "fedcba9876543210", false)]
    [InlineData("", "0123456789abcdef", false)]
    [InlineData("01", "0123456789abcdef", false)]
    [InlineData(null, null, false)]
    public void Recognizes_the_two_identifiers_of_one_android_device(string? left, string? right, bool same)
    {
        Assert.Equal(same, JellyfinSessionController.IsSameDevice(left, right));
        Assert.Equal(same, JellyfinSessionController.IsSameDevice(right, left));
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
        for (var i = 0; i < 4000 && !task.IsCompleted; i++)
        {
            _clock.Advance(TimeSpan.FromMilliseconds(i < 400 ? 50 : 250));
            await Task.WhenAny(task, Task.Delay(1));
        }

        await task;
    }

    private Task AssertNothingPlayed() => _sessions.DidNotReceiveWithAnyArgs().PlayNowAsync(default!, default, default);

    /// <summary>
    /// Behaves like the player of the Android apps: a movie received while another player is open is shown at once,
    /// then the old player finishes closing and takes the new one with it.
    /// </summary>
    private sealed class AndroidPlayer
    {
        private static readonly TimeSpan _closing = TimeSpan.FromMilliseconds(400);
        private TimeProvider _clock = TimeProvider.System;
        private bool _open = true;

        public Guid? Playing { get; private set; } = _videoId;

        public int Openings { get; private set; }

        public void Attach(ISessionController sessions, TimeProvider clock)
        {
            _clock = clock;
            sessions.GetNowPlayingItemId(Arg.Any<string>()).Returns(_ => Playing);
            sessions.StopAsync(default!, default).ReturnsForAnyArgs(_ => { Playing = null; CloseLater(); return Task.CompletedTask; });
            sessions.PlayNowAsync(default!, default, default).ReturnsForAnyArgs(call =>
            {
                if (_open)
                {
                    CloseLater();
                }

                _open = true;
                Openings++;
                Playing = call.Arg<Guid>();
                return Task.CompletedTask;
            });
        }

        private void CloseLater() => _ = _clock.CreateTimer(_ => { _open = false; Playing = null; }, null, _closing, Timeout.InfiniteTimeSpan);
    }
}
