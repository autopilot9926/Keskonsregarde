using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Keskonsregarde.Core;

namespace Jellyfin.Plugin.Keskonsregarde.Services;

/// <summary>
/// Creates one video per draw and the library that shows them, and removes everything when no longer needed.
/// File names come from profile identifiers only, never from what an administrator types.
/// </summary>
public sealed class TriggerVideoService : IDisposable
{
    /// <summary>Name given to the library.</summary>
    public const string LibraryName = "Keskonsregarde";

    private readonly ITriggerLibrary _library;
    private readonly SemaphoreSlim _lock = new(1, 1);

    /// <summary>Initializes a new instance of the <see cref="TriggerVideoService"/> class.</summary>
    /// <param name="library">The Jellyfin library.</param>
    public TriggerVideoService(ITriggerLibrary library)
    {
        _library = library;
    }

    /// <summary>Gets the path of the video of a draw.</summary>
    /// <param name="folder">The folder of the videos.</param>
    /// <param name="profileId">The draw.</param>
    /// <returns>The path.</returns>
    public static string GetVideoPath(string folder, Guid profileId) => Path.Combine(folder, $"{profileId:N}.mp4");

    /// <summary>Makes the files match the settings.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="manageLibrary">
    /// Whether to create or remove the library too. False at startup, so that a library deleted on purpose stays deleted.
    /// </param>
    /// <returns>A task.</returns>
    public async Task SyncAsync(PluginSettings settings, bool manageLibrary)
    {
        ArgumentNullException.ThrowIfNull(settings);

        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!settings.TriggersEnabled)
            {
                if (manageLibrary)
                {
                    await RemoveAsync(settings.VideoFolder).ConfigureAwait(false);
                }

                return;
            }

            var changed = WriteFiles(settings);
            if (manageLibrary && _library.FindName(settings.VideoFolder) is null)
            {
                await _library.CreateAsync(LibraryName, settings.VideoFolder, ReadResource("Library.jpg")).ConfigureAwait(false);
                changed = true;
            }

            if (changed)
            {
                await _library.RefreshAsync(settings.VideoFolder).ConfigureAwait(false);
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>Removes the library and the files, before the plugin is uninstalled.</summary>
    /// <param name="folder">The folder of the videos.</param>
    /// <returns>A task.</returns>
    public async Task UninstallAsync(string folder)
    {
        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            await RemoveAsync(folder).ConfigureAwait(false);
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <inheritdoc />
    public void Dispose() => _lock.Dispose();

    private static bool WriteFiles(PluginSettings settings)
    {
        Directory.CreateDirectory(settings.VideoFolder);
        var expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var changed = false;

        foreach (var profile in settings.Profiles.Where(profile => profile.Enabled && profile.HasOwnVideo))
        {
            var video = GetVideoPath(settings.VideoFolder, profile.Id);
            var title = SecurityElement.Escape(profile.Name);
            Write(video, ReadResource("trigger.mp4"));
            Write(Path.ChangeExtension(video, ".jpg"), ReadResource(GetPicture(profile.Criteria)));
            Write(
                Path.ChangeExtension(video, ".nfo"),
                Encoding.UTF8.GetBytes($"<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<movie><title>{title}</title></movie>\n"));
        }

        foreach (var file in Directory.EnumerateFiles(settings.VideoFolder).Where(file => !expected.Contains(file)).ToList())
        {
            File.Delete(file);
            changed = true;
        }

        return changed;

        void Write(string path, byte[] content)
        {
            expected.Add(path);
            if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(content))
            {
                File.WriteAllBytes(path, content);
                changed = true;
            }
        }
    }

    private static string GetPicture(SelectionCriteria criteria)
        => criteria.Mood == Mood.Any && criteria.Duration != DurationFilter.Any ? "Duration.jpg" : $"{criteria.Mood}.jpg";

    private static byte[] ReadResource(string name)
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream($"Jellyfin.Plugin.Keskonsregarde.Web.Triggers.{name}")
            ?? throw new InvalidOperationException($"Missing embedded resource {name}.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private async Task RemoveAsync(string folder)
    {
        if (_library.FindName(folder) is { } name)
        {
            await _library.RemoveAsync(name).ConfigureAwait(false);
        }

        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
