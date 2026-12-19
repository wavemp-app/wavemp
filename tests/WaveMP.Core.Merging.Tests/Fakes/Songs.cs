using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Merging.Tests.Fakes;

/// <summary>
/// Songs and files of the tests of merges and splits, as the repository gives them.
/// </summary>
internal static class Songs
{
    public static readonly Guid SourceId = Guid.Parse("0193f2a0-0000-7000-8000-000000000001");

    public static TrackMergeSong Song(
        string directoryPath,
        string baseName,
        IEnumerable<Func<Guid, TrackMergeFile>> files,
        int plays = 0,
        int ratings = 0,
        int playlistEntries = 0,
        int favorites = 0,
        Guid? sourceId = null)
    {
        var trackId = Guid.NewGuid();
        return new TrackMergeSong(
            trackId,
            sourceId ?? SourceId,
            directoryPath,
            baseName,
            baseName,
            "Band",
            TimeSpan.FromMinutes(3),
            [.. files.Select(file => file(trackId)).OrderBy(file => file.RelativePath, StringComparer.Ordinal)],
            plays,
            ratings,
            playlistEntries,
            favorites);
    }

    public static Func<Guid, TrackMergeFile> File(
        string relativePath,
        MediaFileKind kind,
        int? bitrate = null,
        int seconds = 180,
        int tags = 6,
        long size = 1000,
        int? width = null,
        int? height = null)
    {
        var id = Guid.NewGuid();
        return trackId => new TrackMergeFile(
            id,
            trackId,
            relativePath,
            relativePath[(relativePath.LastIndexOf('.') + 1)..].ToLowerInvariant(),
            kind,
            size,
            bitrate,
            TimeSpan.FromSeconds(seconds),
            width,
            height,
            tags);
    }

    public static TrackMergeFile FileOf(this TrackMergeSong song, string fileName)
    {
        return song.Files.Single(file => file.FileName == fileName);
    }
}
