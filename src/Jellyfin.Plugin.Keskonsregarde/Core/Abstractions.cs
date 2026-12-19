using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.Keskonsregarde.Core;

/// <summary>Read access to the media library. Isolates the plugin from ILibraryManager.</summary>
public interface IMediaRepository
{
    /// <summary>Gets the movies a user may see.</summary>
    /// <param name="userId">The user, whose library access and parental restrictions apply.</param>
    /// <param name="status">Which movies; sets MovieCandidate.IsPlayed unless it is Any.</param>
    /// <param name="minRating">The minimum community rating, or null.</param>
    /// <returns>The movies; empty when the user does not exist.</returns>
    IReadOnlyList<MovieCandidate> GetMovies(Guid userId, WatchStatus status, double? minRating);

    /// <summary>Gets the movie genres found in the libraries a user may see.</summary>
    /// <param name="userId">The user.</param>
    /// <returns>The genre names, sorted.</returns>
    IReadOnlyList<string> GetGenres(Guid userId);

    /// <summary>Checks that a user may see and play an item.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="itemId">The item.</param>
    /// <returns>True when allowed.</returns>
    bool CanUserPlay(Guid userId, Guid itemId);

    /// <summary>Gets the short videos of the whole server, for administrators only.</summary>
    /// <param name="maxRuntime">The maximum running time.</param>
    /// <returns>The videos, sorted by name.</returns>
    IReadOnlyList<MovieCandidate> GetShortVideos(TimeSpan maxRuntime);
}

/// <summary>Playback events and remote control. Isolates the plugin from ISessionManager.</summary>
public interface ISessionController
{
    /// <summary>Subscribes to playback starts.</summary>
    /// <param name="handler">Called for each playback that starts.</param>
    /// <returns>An object that unsubscribes when disposed.</returns>
    IDisposable SubscribePlaybackStarted(Action<PlaybackStarted> handler);

    /// <summary>Gets what a session is playing.</summary>
    /// <param name="sessionId">The session.</param>
    /// <returns>The item identifier, or null when idle or unknown.</returns>
    Guid? GetNowPlayingItemId(string sessionId);

    /// <summary>Finds the session that receives the commands for a device.</summary>
    /// <param name="sessionId">The session that plays.</param>
    /// <returns>This session, or another one of the same user in the same app on the same device; null when there is none.</returns>
    string? FindControllable(string sessionId);

    /// <summary>Asks a device to stop what it is playing.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task.</returns>
    Task StopAsync(string sessionId, CancellationToken cancellationToken);

    /// <summary>Asks a device to play an item immediately.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task.</returns>
    Task PlayNowAsync(string sessionId, Guid itemId, CancellationToken cancellationToken);

    /// <summary>Displays a message on a device.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="text">The text.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>A task.</returns>
    Task ShowMessageAsync(string sessionId, string text, CancellationToken cancellationToken);
}

/// <summary>A playback that just started.</summary>
/// <param name="SessionId">The session.</param>
/// <param name="UserId">The user who owns the session.</param>
/// <param name="ItemId">The item being played.</param>
/// <param name="ItemPath">The path of the item.</param>
/// <param name="Client">The name of the app.</param>
public sealed record PlaybackStarted(
    string SessionId,
    Guid UserId,
    Guid ItemId,
    string? ItemPath,
    string? Client);

/// <summary>Gives access to the current settings.</summary>
public interface ISettingsProvider
{
    /// <summary>Gets a snapshot of the settings.</summary>
    PluginSettings Current { get; }
}

/// <summary>Picks movies at random.</summary>
public interface IMovieSelector
{
    /// <summary>Draws movies for a user.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="criteria">The criteria.</param>
    /// <param name="count">How many movies, at most.</param>
    /// <param name="remember">Whether to add the result to the anti-repetition history.</param>
    /// <returns>Distinct movies, best matches first. Empty only when the user has access to no movie.</returns>
    IReadOnlyList<MovieCandidate> Draw(Guid userId, SelectionCriteria criteria, int count, bool remember = true);
}

/// <summary>Remembers the last movies suggested to each user.</summary>
public interface ISuggestionHistory
{
    /// <summary>Gets the last suggestions, oldest first.</summary>
    /// <param name="userId">The user.</param>
    /// <returns>A copy of the history.</returns>
    IReadOnlyList<Guid> GetRecent(Guid userId);

    /// <summary>Adds suggestions.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="itemIds">The movies.</param>
    void Remember(Guid userId, IEnumerable<Guid> itemIds);
}

/// <summary>Limits how often each user may call the API.</summary>
public interface IRequestThrottle
{
    /// <summary>Consumes one request.</summary>
    /// <param name="userId">The user.</param>
    /// <returns>False when the user exceeded the limit.</returns>
    bool TryAcquire(Guid userId);
}

/// <summary>The Jellyfin library that shows the trigger videos.</summary>
public interface ITriggerLibrary
{
    /// <summary>Finds the library that contains a folder.</summary>
    /// <param name="folder">The folder.</param>
    /// <returns>The name of the library, or null.</returns>
    string? FindName(string folder);

    /// <summary>Finds the identifier of the library that contains a folder.</summary>
    /// <param name="folder">The folder.</param>
    /// <returns>The identifier, or null.</returns>
    Guid? FindId(string folder);

    /// <summary>Creates the library.</summary>
    /// <param name="name">The name.</param>
    /// <param name="folder">The folder.</param>
    /// <param name="picture">The picture of the library, as JPEG.</param>
    /// <returns>A task.</returns>
    Task CreateAsync(string name, string folder, byte[] picture);

    /// <summary>Scans the library, and only this one.</summary>
    /// <param name="folder">The folder.</param>
    /// <returns>A task that ends with the scan.</returns>
    Task RefreshAsync(string folder);

    /// <summary>Removes the library, not its files.</summary>
    /// <param name="name">The name.</param>
    /// <returns>A task.</returns>
    Task RemoveAsync(string name);
}
