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
        => _sessionManager.Sessions
            .FirstOrDefault(session => string.Equals(session.Id, sessionId, StringComparison.Ordinal))
            ?.NowPlayingItem?.Id;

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
                _handler(new PlaybackStarted(session.Id, session.UserId, item.Id, item.Path, session.SupportsRemoteControl));
            }
        }
    }
}
