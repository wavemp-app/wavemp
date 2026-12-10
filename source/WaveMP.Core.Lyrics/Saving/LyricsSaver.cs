using System.Text;
using Microsoft.Extensions.Logging;
using WaveMP.Core.Lyrics.Downloads;
using WaveMP.Core.Lyrics.Files;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Core.Settings.Groups;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Lyrics.Saving;

/// <summary>
/// Keeps lyrics of a track: as file <c>Song.lrc</c> next to the track, which the folder is read again for at once, so
/// the library knows the file; if the folder is not writable, in the database. The result is stored with the track
/// (see <see cref="LyricsDownload"/>), so the download job does not look the track up again. An existing lyrics file is
/// only replaced when an admin chose, uploaded or restored the lyrics, and only after a checked copy of it is kept in
/// the data folder (see <see cref="ILyricsFileArchive"/>). Lyrics stored in the database give way to other lyrics or to
/// a result without lyrics only after a checked copy of them is kept the same way, so no lyrics are lost.
/// </summary>
internal sealed class LyricsSaver(
    ILyricsRepository repository,
    ILyricsFileStore files,
    ILyricsFileArchive archive,
    ILibraryScanner scanner,
    TimeProvider timeProvider,
    ILogger<LyricsSaver> logger)
{
    private static readonly UTF8Encoding _utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// The path of the lyrics file of a track relative to the media folder.
    /// </summary>
    public static string LyricsFilePathOf(LyricsTrackRow track)
    {
        string fileName = LyricsFileNameOf(track);
        return track.DirectoryPath.Length == 0 ? fileName : $"{track.DirectoryPath}/{fileName}";
    }

    /// <summary>
    /// The lyrics of the track stored in the database (its folder could not be written when they were saved), or
    /// <c>null</c> if it has none.
    /// </summary>
    public static string? StoredLyricsOf(LyricsTrackRow track)
    {
        if (track.Download is not { Status: LyricsDownloadStatus.SavedToDatabase or LyricsDownloadStatus.Uploaded }
            || string.IsNullOrWhiteSpace(track.Download.Content))
        {
            return null;
        }

        return track.Download.Content;
    }

    /// <summary>
    /// Saves the lyrics of a track.
    /// </summary>
    /// <param name="track">The track.</param>
    /// <param name="text">The lyrics, in the LRC format or as plain lines; a file gets them as UTF-8.</param>
    /// <param name="origin">Where the lyrics come from; uploaded lyrics are stored as
    /// <see cref="LyricsDownloadStatus.Uploaded"/>.</param>
    /// <param name="otherVersion">Whether the lyrics belong to another version of the song.</param>
    /// <param name="replace">Whether an existing lyrics file is replaced (lyrics an admin chose or uploaded); it is
    /// kept as a checked copy in the data folder first.</param>
    /// <param name="cancellationToken">Aborts saving.</param>
    public Task<LyricsSaveOutcome> SaveAsync(
        LyricsTrackRow track,
        string text,
        LyricsOrigin origin,
        bool otherVersion,
        bool replace,
        CancellationToken cancellationToken)
    {
        return SaveAsync(track, _utf8.GetBytes(text), text, origin, otherVersion, replace, cancellationToken);
    }

    /// <summary>
    /// Saves the lyrics of a track as they are, byte for byte, e.g. an earlier lyrics file that is restored. Different
    /// lyrics stored in the database are kept as a checked copy first; if that fails, nothing is changed.
    /// </summary>
    /// <param name="track">The track.</param>
    /// <param name="content">The file.</param>
    /// <param name="text">The lyrics of the file, for the database if the folder is not writable.</param>
    /// <param name="origin">Where the lyrics come from.</param>
    /// <param name="otherVersion">Whether the lyrics belong to another version of the song.</param>
    /// <param name="replace">Whether an existing lyrics file is replaced; it is kept as a checked copy in the data
    /// folder first.</param>
    /// <param name="cancellationToken">Aborts saving.</param>
    public async Task<LyricsSaveOutcome> SaveAsync(
        LyricsTrackRow track,
        ReadOnlyMemory<byte> content,
        string text,
        LyricsOrigin origin,
        bool otherVersion,
        bool replace,
        CancellationToken cancellationToken)
    {
        // Automatic processes never replace a lyrics file.
        if (track.LyricsFilePath is not null && !replace)
        {
            return LyricsSaveOutcome.FileExists;
        }

        // The lyrics stored in the database are dropped or replaced below, unless they are these lyrics.
        if (!await KeepStoredAsync(track, text))
        {
            return LyricsSaveOutcome.BackupFailed;
        }

        string path = track.LyricsFilePath ?? LyricsFilePathOf(track);
        LyricsFileWriteStatus written = track.LyricsFilePath is null
            ? await files.CreateAsync(track.SourceId, path, content, cancellationToken)
            : LyricsFileWriteStatus.Exists;
        if (written == LyricsFileWriteStatus.Exists)
        {
            if (!replace)
            {
                return LyricsSaveOutcome.FileExists;
            }

            // A lyrics file that is there is replaced; its folder is writable or the lyrics cannot be saved, since the
            // file would hide lyrics in the database.
            written = await files.ReplaceAsync(track.SourceId, path, content, cancellationToken);
            switch (written)
            {
                case LyricsFileWriteStatus.BackupFailed:
                    return LyricsSaveOutcome.BackupFailed;
                case not LyricsFileWriteStatus.Created:
                    return LyricsSaveOutcome.FileNotWritable;
            }
        }

        if (written == LyricsFileWriteStatus.NotWritable)
        {
            LyricsDownloadStatus inDatabase = origin == LyricsOrigin.Download
                ? LyricsDownloadStatus.SavedToDatabase
                : LyricsDownloadStatus.Uploaded;
            return await StoreAsync(track, inDatabase, text, otherVersion, cancellationToken)
                ? LyricsSaveOutcome.SavedToDatabase
                : LyricsSaveOutcome.TrackNotFound;
        }

        LyricsDownloadStatus asFile = origin == LyricsOrigin.Download
            ? LyricsDownloadStatus.SavedToFile
            : LyricsDownloadStatus.Uploaded;
        bool saved = await StoreAsync(track, asFile, null, otherVersion, cancellationToken);
        await RefreshFolderAsync(track, path);
        logger.LogInformation("Lyrics of track {TrackId} saved as {File}", track.TrackId, path);
        return saved ? LyricsSaveOutcome.SavedToFile : LyricsSaveOutcome.TrackNotFound;
    }

    /// <summary>
    /// Stores the result of a lookup without lyrics with the track (e.g. not found, instrumental), with the current
    /// version of the rules of the lookup. Lyrics stored in the database, which the result replaces, are kept as a
    /// checked copy first. Returns <see cref="LyricsSaveOutcome.SavedToDatabase"/> once the result is stored,
    /// <see cref="LyricsSaveOutcome.BackupFailed"/> if the stored lyrics could not be kept (nothing was changed) and
    /// <see cref="LyricsSaveOutcome.TrackNotFound"/> if the track is gone in the meantime.
    /// </summary>
    public async Task<LyricsSaveOutcome> SaveResultAsync(
        LyricsTrackRow track,
        LyricsDownloadStatus status,
        CancellationToken cancellationToken)
    {
        if (!await KeepStoredAsync(track, null))
        {
            return LyricsSaveOutcome.BackupFailed;
        }

        return await StoreAsync(track, status, null, otherVersion: false, cancellationToken)
            ? LyricsSaveOutcome.SavedToDatabase
            : LyricsSaveOutcome.TrackNotFound;
    }

    /// <summary>
    /// The name the lyrics file of a track has or would have, e.g. <c>Song.lrc</c>.
    /// </summary>
    private static string LyricsFileNameOf(LyricsTrackRow track)
    {
        return $"{track.BaseName}.{LibrarySettings.LyricsExtension}";
    }

    /// <summary>
    /// Keeps the lyrics of the track stored in the database as a checked copy in the data folder, unless it has none
    /// or they equal <paramref name="next"/>, the lyrics that follow them. Returns <c>false</c> if they could not be
    /// kept; then they must not be replaced.
    /// </summary>
    private async Task<bool> KeepStoredAsync(LyricsTrackRow track, string? next)
    {
        if (StoredLyricsOf(track) is not { } stored || string.Equals(stored, next, StringComparison.Ordinal))
        {
            return true;
        }

        return await archive.KeepStoredAsync(
            track.SourceId,
            track.DirectoryPath,
            LyricsFileNameOf(track),
            _utf8.GetBytes(stored)) is not null;
    }

    /// <summary>
    /// Stores the result of a lookup with the track, with the current version of the rules of the lookup. Returns
    /// <c>false</c> if the track is gone in the meantime.
    /// </summary>
    private Task<bool> StoreAsync(
        LyricsTrackRow track,
        LyricsDownloadStatus status,
        string? content,
        bool otherVersion,
        CancellationToken cancellationToken)
    {
        return repository.SaveDownloadAsync(
            new LyricsDownload
            {
                TrackId = track.TrackId,
                Status = status,
                Content = content,
                CheckedAt = timeProvider.GetUtcNow(),
                OtherVersion = otherVersion,
                MatcherVersion = LrclibMatcher.Version,
            },
            cancellationToken);
    }

    /// <summary>
    /// Reads the folder of the track again, so the new lyrics file becomes part of the library. If that fails, the
    /// next scan finds the file.
    /// </summary>
    private async Task RefreshFolderAsync(LyricsTrackRow track, string path)
    {
        try
        {
            await scanner.RefreshFolderAsync(
                track.SourceId,
                track.DirectoryPath,
                [path],
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "The folder {Folder} could not be read again after saving lyrics; the next scan finds them",
                track.DirectoryPath);
        }
    }
}
