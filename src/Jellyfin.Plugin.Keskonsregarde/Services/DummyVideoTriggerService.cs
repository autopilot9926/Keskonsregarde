using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Keskonsregarde.Core;
using Jellyfin.Plugin.Keskonsregarde.Security;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Keskonsregarde.Services;

/// <summary>Replaces a trigger video by a random movie on the device that started it.</summary>
public sealed partial class DummyVideoTriggerService : IHostedService, IDisposable
{
    private static readonly TimeSpan _pollInterval = TimeSpan.FromMilliseconds(250);

    // How long a device may take to stop, then to close its player once it said so.
    private static readonly TimeSpan _stopTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan _settleDelay = TimeSpan.FromMilliseconds(1200);

    // After this time, a device that still plays the video has ignored the movie.
    private static readonly TimeSpan _ignoredAfter = TimeSpan.FromSeconds(6);

    private readonly ISessionController _sessions;
    private readonly IMediaRepository _repository;
    private readonly IMovieSelector _selector;
    private readonly ISettingsProvider _settings;
    private readonly CooldownTracker _cooldown;
    private readonly TimeProvider _clock;
    private readonly ILogger<DummyVideoTriggerService> _logger;

    private readonly CancellationTokenSource _stopping = new();
    private readonly ConcurrentDictionary<Task, byte> _running = new();
    private IDisposable? _subscription;

    /// <summary>Initializes a new instance of the <see cref="DummyVideoTriggerService"/> class.</summary>
    /// <param name="sessions">Playback events and remote control.</param>
    /// <param name="repository">The media library.</param>
    /// <param name="selector">The selection engine.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="cooldown">The anti-bounce.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="logger">The logger.</param>
    public DummyVideoTriggerService(
        ISessionController sessions,
        IMediaRepository repository,
        IMovieSelector selector,
        ISettingsProvider settings,
        CooldownTracker cooldown,
        TimeProvider clock,
        ILogger<DummyVideoTriggerService> logger)
    {
        _sessions = sessions;
        _repository = repository;
        _selector = selector;
        _settings = settings;
        _cooldown = cooldown;
        _clock = clock;
        _logger = logger;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _subscription ??= _sessions.SubscribePlaybackStarted(OnPlaybackStarted);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _subscription?.Dispose();
        _subscription = null;

        await _stopping.CancelAsync().ConfigureAwait(false);

        // HandleAsync never throws, so only the host deadline can interrupt this wait.
        await Task.WhenAll(_running.Keys).WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _subscription?.Dispose();
        _stopping.Dispose();
    }

    /// <summary>Handles one playback start.</summary>
    /// <param name="playback">The playback.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task that never fails.</returns>
    internal async Task HandleAsync(PlaybackStarted playback, CancellationToken cancellationToken)
    {
        try
        {
            var settings = _settings.Current;
            if (!settings.TriggersEnabled)
            {
                return;
            }

            var profile = settings.Profiles.FirstOrDefault(p => p.Enabled && p.Matches(playback.ItemId, playback.ItemPath));
            if (profile is null)
            {
                return;
            }

            if (playback.UserId == Guid.Empty)
            {
                LogNoUser(profile.Name);
                return;
            }

            if (!_cooldown.TryEnter(playback.SessionId, settings.Cooldown))
            {
                LogCooldown(profile.Name);
                return;
            }

            await PlayRandomMovieAsync(playback, profile, settings, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The server is stopping.
        }
#pragma warning disable CA1031 // Last line of defense: a failed draw must never disturb the server.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogFailure(ex);
        }
    }

    private static string FormatMessage(string template, MovieCandidate movie)
    {
        // Without a year, "{title} ({year})" must not become "Title ()".
        var text = movie.Year is { } year
            ? template.Replace("{year}", year.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            : template.Replace("({year})", string.Empty, StringComparison.Ordinal).Replace("{year}", string.Empty, StringComparison.Ordinal);

        // The title comes last so that a title containing a placeholder is left alone.
        return text.Replace("{title}", movie.Name, StringComparison.Ordinal).Trim();
    }

    private void OnPlaybackStarted(PlaybackStarted playback)
    {
        var task = HandleAsync(playback, _stopping.Token);
        if (task.IsCompleted)
        {
            return;
        }

        _running.TryAdd(task, 0);
        _ = task.ContinueWith(
            completed => _running.TryRemove(completed, out _),
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private async Task PlayRandomMovieAsync(
        PlaybackStarted playback,
        TriggerProfile profile,
        PluginSettings settings,
        CancellationToken cancellationToken)
    {
        // Many players ignore commands received while they are still opening the first video.
        await Task.Delay(settings.PlayDelay, _clock, cancellationToken).ConfigureAwait(false);

        if (HasMovedOn(playback))
        {
            LogPlaybackChanged(profile.Name);
            return;
        }

        if (_sessions.FindControllable(playback.SessionId) is not { } target)
        {
            LogNotControllable(profile.Name, playback.Client);
            return;
        }

        if (_selector.Draw(playback.UserId, profile.Criteria, 1) is not [var movie, ..])
        {
            LogNoMatch(profile.Name);
            await TryShowMessageAsync(target, settings.NoMatchMessage, cancellationToken).ConfigureAwait(false);
            return;
        }

        // Candidates are already limited to what the user may see; this also checks the playback permission.
        if (!_repository.CanUserPlay(playback.UserId, movie.Id))
        {
            LogNotAllowed(profile.Name);
            return;
        }

        // The Android apps open the player of the movie before they close the one of the video, and that closes both.
        var stopFirst = playback.Client?.Contains("Android", StringComparison.OrdinalIgnoreCase) == true;
        if (stopFirst && !await StopVideoAsync(playback, target, cancellationToken).ConfigureAwait(false))
        {
            LogPlaybackChanged(profile.Name);
            return;
        }

        if (settings.ShowMessage)
        {
            await TryShowMessageAsync(target, FormatMessage(settings.MessageTemplate, movie), cancellationToken).ConfigureAwait(false);
        }

        await _sessions.PlayNowAsync(target, movie.Id, cancellationToken).ConfigureAwait(false);
        LogPlayed(profile.Name, movie.Id, playback.Client);

        // Any other app that keeps playing the video gets the same treatment as the Android ones.
        if (!stopFirst
            && !await WaitForEndAsync(playback, _ignoredAfter, cancellationToken).ConfigureAwait(false)
            && await StopVideoAsync(playback, target, cancellationToken).ConfigureAwait(false))
        {
            await _sessions.PlayNowAsync(target, movie.Id, cancellationToken).ConfigureAwait(false);
            LogPlayedAgain(profile.Name, playback.Client);
        }
    }

    /// <summary>Stops the video and lets the player close.</summary>
    /// <returns>False when the device started something else meanwhile.</returns>
    private async Task<bool> StopVideoAsync(PlaybackStarted playback, string target, CancellationToken cancellationToken)
    {
        await _sessions.StopAsync(target, cancellationToken).ConfigureAwait(false);
        await WaitForEndAsync(playback, _stopTimeout, cancellationToken).ConfigureAwait(false);
        await Task.Delay(_settleDelay, _clock, cancellationToken).ConfigureAwait(false);
        return !HasMovedOn(playback);
    }

    private async Task<bool> WaitForEndAsync(PlaybackStarted playback, TimeSpan timeout, CancellationToken cancellationToken)
    {
        for (var waited = TimeSpan.Zero; waited < timeout; waited += _pollInterval)
        {
            if (_sessions.GetNowPlayingItemId(playback.SessionId) != playback.ItemId)
            {
                return true;
            }

            await Task.Delay(_pollInterval, _clock, cancellationToken).ConfigureAwait(false);
        }

        return false;
    }

    private bool HasMovedOn(PlaybackStarted playback)
        => _sessions.GetNowPlayingItemId(playback.SessionId) is { } current && current != playback.ItemId;

    private async Task TryShowMessageAsync(string sessionId, string text, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        try
        {
            await _sessions.ShowMessageAsync(sessionId, text, cancellationToken).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // The message is a bonus: the movie must start even if it cannot be shown.
        catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
        {
            LogMessageFailure(ex);
        }
    }

    // Neither user names, session identifiers nor paths are logged.
    [LoggerMessage(Level = LogLevel.Information, Message = "Trigger '{Profile}': movie {MovieId} sent to {Client}")]
    private partial void LogPlayed(string profile, Guid movieId, string? client);

    [LoggerMessage(Level = LogLevel.Information, Message = "Trigger '{Profile}': {Client} kept playing the video, so the movie was sent again")]
    private partial void LogPlayedAgain(string profile, string? client);

    [LoggerMessage(Level = LogLevel.Information, Message = "Trigger '{Profile}': no movie matches the criteria")]
    private partial void LogNoMatch(string profile);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Trigger '{Profile}' ignored: cooldown in progress")]
    private partial void LogCooldown(string profile);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Trigger '{Profile}' abandoned: the device moved on to something else")]
    private partial void LogPlaybackChanged(string profile);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Trigger '{Profile}' ignored: the session has no user")]
    private partial void LogNoUser(string profile);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Trigger '{Profile}' ignored: {Client} does not accept remote control")]
    private partial void LogNotControllable(string profile, string? client);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Trigger '{Profile}' ignored: the user may not play the chosen movie")]
    private partial void LogNotAllowed(string profile);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The message could not be displayed on the device")]
    private partial void LogMessageFailure(Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The trigger video could not be replaced by a movie")]
    private partial void LogFailure(Exception exception);
}
