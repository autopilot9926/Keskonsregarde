using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Keskonsregarde.Core;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Session;
using MediaBrowser.Model.Session;
using ISessionController = Jellyfin.Plugin.Keskonsregarde.Core.ISessionController;

namespace Jellyfin.Plugin.Keskonsregarde.Infrastructure;

/// <summary>The only class that talks to ISessionManager.</summary>
public sealed class JellyfinSessionController : ISessionController
{
    private const long MessageTimeoutMs = 6000;
    private const int MinDeviceIdLength = 8;

    private readonly ISessionManager _sessionManager;

    /// <summary>Initializes a new instance of the <see cref="JellyfinSessionController"/> class.</summary>
    /// <param name="sessionManager">The Jellyfin session manager.</param>
    public JellyfinSessionController(ISessionManager sessionManager)
    {
        _sessionManager = sessionManager;
    }

    /// <inheritdoc />
    public IDisposable SubscribePlaybackStarted(Action<PlaybackStarted> handler)
        => new Subscription(_sessionManager, handler);

    /// <inheritdoc />
    public Guid? GetNowPlayingItemId(string sessionId)
        => Find(sessionId)?.NowPlayingItem?.Id;

    /// <inheritdoc />
    public string? FindControllable(string sessionId)
    {
        if (Find(sessionId) is not { } playing)
        {
            return null;
        }

        if (playing.SupportsRemoteControl)
        {
            return playing.Id;
        }

        // After a sign-in, the Android app has two sessions: its interface, which receives the commands, and its
        // player, which reports the playback and adds the user to the device identifier.
        return _sessionManager.Sessions
            .Where(session => session.SupportsRemoteControl
                && session.UserId == playing.UserId
                && !session.UserId.Equals(Guid.Empty)
                && string.Equals(session.Client, playing.Client, StringComparison.Ordinal)
                && IsSameDevice(session.DeviceId, playing.DeviceId))
            .MaxBy(session => session.LastActivityDate)
            ?.Id;
    }

    /// <inheritdoc />
    public Task StopAsync(string sessionId, CancellationToken cancellationToken)
        => _sessionManager.SendPlaystateCommand(
            string.Empty,
            sessionId,
            new PlaystateRequest { Command = PlaystateCommand.Stop },
            cancellationToken);

    /// <inheritdoc />
    public Task PlayNowAsync(string sessionId, Guid itemId, CancellationToken cancellationToken)
        => _sessionManager.SendPlayCommand(
            string.Empty,
            sessionId,
            new PlayRequest { ItemIds = [itemId], PlayCommand = PlayCommand.PlayNow, StartPositionTicks = 0 },
            cancellationToken);

    /// <inheritdoc />
    public Task ShowMessageAsync(string sessionId, string text, CancellationToken cancellationToken)
        => _sessionManager.SendMessageCommand(
            string.Empty,
            sessionId,
            new MessageCommand { Header = "Keskonsregarde", Text = text, TimeoutMs = MessageTimeoutMs },
            cancellationToken);

    /// <summary>Tells whether two identifiers designate one device: the Android app adds the user to the second one.</summary>
    /// <param name="left">An identifier.</param>
    /// <param name="right">Another identifier.</param>
    /// <returns>True when one starts with the other.</returns>
    internal static bool IsSameDevice(string? left, string? right)
        => left?.Length >= MinDeviceIdLength
            && right?.Length >= MinDeviceIdLength
            && (left.StartsWith(right, StringComparison.Ordinal) || right.StartsWith(left, StringComparison.Ordinal));

    private SessionInfo? Find(string sessionId)
        => _sessionManager.Sessions.FirstOrDefault(session => string.Equals(session.Id, sessionId, StringComparison.Ordinal));

    private sealed class Subscription : IDisposable
    {
        private readonly ISessionManager _sessionManager;
        private readonly Action<PlaybackStarted> _handler;

        public Subscription(ISessionManager sessionManager, Action<PlaybackStarted> handler)
        {
            _sessionManager = sessionManager;
            _handler = handler;
            _sessionManager.PlaybackStart += OnPlaybackStart;
        }

        public void Dispose() => _sessionManager.PlaybackStart -= OnPlaybackStart;

        private void OnPlaybackStart(object? sender, PlaybackProgressEventArgs e)
        {
            if (e.Session is { Id: not null } session && e.Item is { } item)
            {
                _handler(new PlaybackStarted(session.Id, session.UserId, item.Id, item.Path, session.Client));
            }
        }
    }
}
