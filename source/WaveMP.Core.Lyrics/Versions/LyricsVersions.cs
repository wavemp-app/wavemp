using System.Text;
using WaveMP.Core.Lyrics.Documents;
using WaveMP.Core.Lyrics.Files;
using WaveMP.Core.Lyrics.Parsers;
using WaveMP.Core.Lyrics.Saving;
using WaveMP.Core.Metadata.Files;
using WaveMP.Core.Settings.Groups;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Lyrics.Versions;

internal sealed class LyricsVersions(
    ILyricsRepository tracks,
    IReplacedLyricsFileRepository repository,
    ILyricsFileArchive archive,
    ILyricsFileStore files,
    LyricsSaver saver) : ILyricsVersions
{
    /// <summary>
    /// Most lines of the preview of an earlier lyrics file.
    /// </summary>
    internal const int PreviewLines = 3;

    /// <summary>
    /// Longest line of the preview, in characters.
    /// </summary>
    internal const int PreviewLineLength = 120;

    private static readonly UTF8Encoding _utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public async Task<IReadOnlyList<LyricsVersion>?> ListAsync(
        Guid trackId,
        CancellationToken cancellationToken = default)
    {
        if (await tracks.FindTrackAsync(trackId, cancellationToken) is not { } track)
        {
            return null;
        }

        List<ReplacedLyricsFile> kept = [.. (await repository.ListInFolderAsync(
                track.SourceId,
                track.DirectoryPath,
                cancellationToken))
            .Where(file => Holds(track, file.FileName) && archive.Exists(file))];
        if (kept.Count == 0)
        {
            return [];
        }

        string? current = await CurrentHashAsync(track, cancellationToken);
        List<LyricsVersion> versions = [];
        foreach (ReplacedLyricsFile file in kept)
        {
            // A damaged copy is listed without lines; restoring it is refused.
            LyricsDocument document = await archive.ReadAsync(file, cancellationToken) is { } copy
                ? LrcParser.Parse(LyricsText.Decode(copy))
                : LyricsDocument.Empty;
            List<string> lines = [.. document.Lines.Select(line => line.Text.Trim()).Where(text => text.Length > 0)];
            versions.Add(new LyricsVersion(
                file.Id,
                file.FileName,
                file.Origin,
                file.ReplacedAt,
                file.Size,
                string.Equals(file.Sha256, current, StringComparison.Ordinal),
                document.Type,
                lines.Count,
                [.. lines.Take(PreviewLines).Select(Shorten)]));
        }

        return versions;
    }

    public async Task<LyricsVersionRestoreStatus> RestoreAsync(
        Guid trackId,
        Guid versionId,
        CancellationToken cancellationToken = default)
    {
        if (await tracks.FindTrackAsync(trackId, cancellationToken) is not { } track)
        {
            return LyricsVersionRestoreStatus.TrackNotFound;
        }

        ReplacedLyricsFile? file = await repository.FindAsync(versionId, cancellationToken);
        if (file is null
            || file.SourceId != track.SourceId
            || !string.Equals(file.DirectoryPath, track.DirectoryPath, StringComparison.Ordinal)
            || !Holds(track, file.FileName)
            || !archive.Exists(file))
        {
            return LyricsVersionRestoreStatus.VersionNotFound;
        }

        if (await archive.ReadAsync(file, cancellationToken) is not { } content)
        {
            return LyricsVersionRestoreStatus.VersionDamaged;
        }

        LyricsSaveOutcome outcome = await saver.SaveAsync(
            track,
            content,
            LyricsText.Decode(content),
            LyricsOrigin.Restore,
            otherVersion: false,
            replace: true,
            cancellationToken);
        return outcome switch
        {
            LyricsSaveOutcome.SavedToFile or LyricsSaveOutcome.SavedToDatabase => LyricsVersionRestoreStatus.Restored,
            LyricsSaveOutcome.BackupFailed => LyricsVersionRestoreStatus.BackupFailed,
            LyricsSaveOutcome.TrackNotFound => LyricsVersionRestoreStatus.TrackNotFound,
            _ => LyricsVersionRestoreStatus.FileNotWritable,
        };
    }

    /// <summary>
    /// The SHA-256 of the lyrics the song has now: of its lyrics file, otherwise of its lyrics stored in the database
    /// as UTF-8, as they are kept when they are replaced; <c>null</c> without such lyrics.
    /// </summary>
    private async Task<string?> CurrentHashAsync(LyricsTrackRow track, CancellationToken cancellationToken)
    {
        if (track.LyricsFilePath is { } path)
        {
            return await files.ReadContentAsync(track.SourceId, path, cancellationToken) is { } content
                ? VerifiedCopies.HashOf(content)
                : null;
        }

        return LyricsSaver.StoredLyricsOf(track) is { } stored ? VerifiedCopies.HashOf(_utf8.GetBytes(stored)) : null;
    }

    /// <summary>
    /// Whether a file of the folder of the song is in the place of its lyrics file: its base name with the extension of
    /// lyrics files, without regard to case.
    /// </summary>
    internal static bool Holds(LyricsTrackRow track, string fileName)
    {
        return string.Equals(
                Path.GetFileNameWithoutExtension(fileName),
                track.BaseName,
                StringComparison.OrdinalIgnoreCase)
            && string.Equals(
                Path.GetExtension(fileName).TrimStart('.'),
                LibrarySettings.LyricsExtension,
                StringComparison.OrdinalIgnoreCase);
    }

    private static string Shorten(string line)
    {
        return line.Length <= PreviewLineLength ? line : line[..(PreviewLineLength - 1)].TrimEnd() + "…";
    }
}
