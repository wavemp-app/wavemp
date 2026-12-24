using Microsoft.Extensions.Options;
using WaveMP.Core.Playlists.Options;

namespace WaveMP.Core.Playlists.Imports.Uploads;

/// <summary>
/// Keeps the uploaded playlist files in memory while the profile maps and previews them: each for
/// <see cref="PlaylistOptions.ImportUploadLifetime"/> after its last use, at most
/// <see cref="PlaylistOptions.MaxImportUploadsPerUser"/> per profile and
/// <see cref="PlaylistOptions.MaxImportUploadBytes"/> in all; a new file removes the oldest ones beyond that. A
/// restart forgets them; the client uploads the file again.
/// </summary>
internal sealed class PlaylistUploadStore(TimeProvider timeProvider, IOptions<PlaylistOptions> options)
{
    private readonly Lock _lock = new();
    private readonly List<PlaylistUpload> _uploads = [];

    public PlaylistUpload Add(Guid userId, byte[] content, string? fileName)
    {
        PlaylistOptions limits = options.Value;
        DateTimeOffset now = timeProvider.GetUtcNow();
        PlaylistUpload upload = new(
            Guid.CreateVersion7(now),
            userId,
            fileName,
            content,
            now + limits.ImportUploadLifetime);
        lock (_lock)
        {
            RemoveExpired(now);
            List<PlaylistUpload> own = [.. _uploads.Where(stored => stored.UserId == userId)];
            foreach (PlaylistUpload oldest in own.Take(Math.Max(0, own.Count - limits.MaxImportUploadsPerUser + 1)))
            {
                _uploads.Remove(oldest);
            }

            long bytes = _uploads.Sum(stored => (long)stored.Content.Length) + content.Length;
            while (_uploads.Count > 0 && bytes > limits.MaxImportUploadBytes)
            {
                bytes -= _uploads[0].Content.Length;
                _uploads.RemoveAt(0);
            }

            _uploads.Add(upload);
        }

        return upload;
    }

    /// <summary>
    /// The upload of the profile with the id, kept for another lifetime; <c>null</c> if there is none.
    /// </summary>
    public PlaylistUpload? Find(Guid userId, Guid id)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        lock (_lock)
        {
            RemoveExpired(now);
            int index = _uploads.FindIndex(stored => stored.Id == id && stored.UserId == userId);
            if (index < 0)
            {
                return null;
            }

            PlaylistUpload touched = _uploads[index] with { ExpiresAt = now + options.Value.ImportUploadLifetime };
            _uploads[index] = touched;
            return touched;
        }
    }

    public bool Remove(Guid userId, Guid id)
    {
        lock (_lock)
        {
            return _uploads.RemoveAll(stored => stored.Id == id && stored.UserId == userId) > 0;
        }
    }

    private void RemoveExpired(DateTimeOffset now)
    {
        _uploads.RemoveAll(stored => stored.ExpiresAt <= now);
    }
}
