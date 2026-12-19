using WaveMP.Core.Merging.Files;
using WaveMP.Core.Organizing.Templates;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Merging.Splits;

/// <summary>
/// Plans the split of a song. Pure. The chosen files get the new base name in the folder of the song and keep their
/// extension; each of the two songs needs an audio file or a video.
/// </summary>
public static class TrackSplitPlans
{
    /// <summary>
    /// The most base names <see cref="Candidates"/> offers.
    /// </summary>
    public const int MaxCandidates = 100;

    /// <summary>
    /// Why the chosen files cannot become a song of their own, or <c>null</c> if they can. No chosen files is fine for
    /// a preview, which then only shows the files.
    /// </summary>
    public static TrackSplitStatus? Check(TrackMergeSong song, IReadOnlyCollection<Guid> fileIds)
    {
        ArgumentNullException.ThrowIfNull(song);
        ArgumentNullException.ThrowIfNull(fileIds);
        HashSet<Guid> chosen = [.. fileIds];
        if (chosen.Any(id => song.Files.All(file => file.Id != id)))
        {
            return TrackSplitStatus.FileNotFound;
        }

        if (chosen.Count == 0)
        {
            return null;
        }

        bool newHasMedia = song.Files.Any(file => chosen.Contains(file.Id) && IsMedia(file));
        bool oldHasMedia = song.Files.Any(file => !chosen.Contains(file.Id) && IsMedia(file));
        return newHasMedia && oldHasMedia ? null : TrackSplitStatus.NeedsMedia;
    }

    /// <summary>
    /// The base names WaveMP proposes for the chosen files, best first: the base name of the song with " (Video)" for
    /// videos, " (Audio)" for audio files, otherwise " (2)"; then with a number, e.g. " (Video 2)". The caller takes
    /// the first one that is free.
    /// </summary>
    public static IEnumerable<string> Candidates(TrackMergeSong song, IReadOnlyCollection<Guid> fileIds)
    {
        ArgumentNullException.ThrowIfNull(song);
        HashSet<Guid> chosen = [.. fileIds];
        MediaFileKind[] kinds = [.. song.Files
            .Where(file => chosen.Contains(file.Id) && IsMedia(file))
            .Select(file => file.Kind)
            .Distinct()];
        string? label = kinds switch
        {
            [MediaFileKind.Video] => "Video",
            [MediaFileKind.Audio] => "Audio",
            _ => null,
        };
        int reserved = ReservedBytesOf(song);
        for (int number = 1; number <= MaxCandidates; number++)
        {
            string suffix = (label, number) switch
            {
                (null, _) => $" ({number + 1})",
                (_, 1) => $" ({label})",
                _ => $" ({label} {number})",
            };
            string candidate = PathNameSanitizer.SanitizeName(song.BaseName, reserved + suffix.Length) + suffix;
            yield return PathNameSanitizer.SanitizeName(candidate, reserved);
        }
    }

    /// <summary>
    /// Whether the base name is fine for the new song: a valid file name as the organizer makes them (see
    /// <see cref="PathNameSanitizer"/>), not the base name of the song, and short enough for every file of the song
    /// and for the scan.
    /// </summary>
    /// <param name="song">The song.</param>
    /// <param name="baseName">The base name.</param>
    /// <param name="maxPathBytes">The longest relative path the scan takes, in UTF-8 bytes.</param>
    public static bool IsValidName(TrackMergeSong song, string baseName, int maxPathBytes)
    {
        ArgumentNullException.ThrowIfNull(song);
        if (string.IsNullOrEmpty(baseName)
            || PathNameSanitizer.SanitizeName(baseName, ReservedBytesOf(song)) != baseName
            || string.Equals(baseName, song.BaseName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return song.Files.All(file => PathNameSanitizer.ByteCountOf(
            SongPaths.PathOf(song.DirectoryPath, baseName, file.FileName)) <= maxPathBytes);
    }

    /// <summary>
    /// The files of the song with the new path of each chosen file.
    /// </summary>
    public static TrackSplitPreview Plan(
        TrackMergeSong song,
        IReadOnlyCollection<Guid> fileIds,
        string baseName,
        string proposedBaseName)
    {
        ArgumentNullException.ThrowIfNull(song);
        HashSet<Guid> chosen = [.. fileIds];
        return new TrackSplitPreview(
            song,
            baseName,
            proposedBaseName,
            [.. song.Files.Select(file => chosen.Contains(file.Id)
                ? new TrackSplitPlannedFile(file, true, SongPaths.PathOf(song.DirectoryPath, baseName, file.FileName))
                : new TrackSplitPlannedFile(file, false, file.RelativePath))]);
    }

    private static bool IsMedia(TrackMergeFile file)
    {
        return file.Kind is MediaFileKind.Audio or MediaFileKind.Video;
    }

    /// <summary>
    /// The UTF-8 bytes a base name of the song leaves free for the longest extension of its files and its dot.
    /// </summary>
    private static int ReservedBytesOf(TrackMergeSong song)
    {
        return song.Files
            .Select(file => SongPaths.ExtensionOf(file.FileName))
            .Select(extension => extension.Length == 0 ? 0 : PathNameSanitizer.ByteCountOf(extension) + 1)
            .DefaultIfEmpty(0)
            .Max();
    }
}
