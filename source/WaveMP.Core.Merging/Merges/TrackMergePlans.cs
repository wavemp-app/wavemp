using WaveMP.Core.Merging.Files;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Merging.Merges;

/// <summary>
/// Plans a merge of songs into one. Pure.
/// <list type="number">
/// <item>Of all audio files of the songs the merged song keeps one, and of all videos one: the one the admin chose,
/// otherwise the best one (see <see cref="Rank"/>). The other audio files and videos go into the trash.</item>
/// <item>The song of the kept video stays, otherwise the song of the kept audio file: it keeps its id, its folder and
/// its base name. The kept audio file of another song gets this folder and base name and keeps its extension, so the
/// song switches between audio and video.</item>
/// <item>Pictures and lyrics files of the songs that go get the folder and base name as well. If the merged song has a
/// file of that name already, the one of the song that stays wins, then the one of the song of the kept audio file,
/// then the others in the order of the songs; the others go into the trash.</item>
/// </list>
/// </summary>
public static class TrackMergePlans
{
    /// <summary>
    /// The most songs one merge takes.
    /// </summary>
    public const int MaxSongs = 10;

    /// <summary>
    /// The plan, or why there is none. All songs must exist (<paramref name="songs"/> has one entry per id of the
    /// request, in its order).
    /// </summary>
    public static TrackMergeResult Plan(IReadOnlyList<TrackMergeSong> songs, TrackMergeRequest request)
    {
        ArgumentNullException.ThrowIfNull(songs);
        ArgumentNullException.ThrowIfNull(request);
        if (songs.Count < 2 || songs.Count > MaxSongs)
        {
            return TrackMergeResult.Failure(TrackMergeStatus.Invalid);
        }

        if (songs.Select(song => song.SourceId).Distinct().Count() > 1)
        {
            return TrackMergeResult.Failure(TrackMergeStatus.SourcesDiffer);
        }

        TrackMergeFile[] all = [.. songs.SelectMany(song => song.Files)];
        TrackMergeFile[] audio = [.. Rank(all.Where(file => file.Kind == MediaFileKind.Audio))];
        TrackMergeFile[] video = [.. Rank(all.Where(file => file.Kind == MediaFileKind.Video))];
        if (!TryChoose(audio, request.AudioFileId, out TrackMergeFile? keptAudio)
            || !TryChoose(video, request.VideoFileId, out TrackMergeFile? keptVideo))
        {
            return TrackMergeResult.Failure(TrackMergeStatus.FileNotFound);
        }

        if ((keptVideo ?? keptAudio) is not { } anchor)
        {
            // Songs without audio and video do not exist; nothing to merge.
            return TrackMergeResult.Failure(TrackMergeStatus.Invalid);
        }

        TrackMergeSong target = songs.First(song => song.TrackId == anchor.TrackId);
        string directoryPath = anchor.DirectoryPath;
        string baseName = SongPaths.BaseNameOf(anchor.FileName);
        List<TrackMergeSong> order = [target];
        if (keptAudio is not null && keptAudio.TrackId != target.TrackId)
        {
            order.Add(songs.First(song => song.TrackId == keptAudio.TrackId));
        }

        order.AddRange(songs.Where(song => !order.Contains(song)));
        HashSet<string> claimed = new(StringComparer.OrdinalIgnoreCase);
        List<TrackMergePlannedFile> planned = [];
        foreach (TrackMergeFile file in new[] { keptVideo, keptAudio }.OfType<TrackMergeFile>())
        {
            planned.Add(Place(file, directoryPath, baseName));
            claimed.Add(planned[^1].NewRelativePath!);
        }

        foreach (TrackMergeFile file in order.SelectMany(song => song.Files))
        {
            if (file == keptAudio || file == keptVideo)
            {
                continue;
            }

            if (file.Kind is MediaFileKind.Audio or MediaFileKind.Video)
            {
                planned.Add(new TrackMergePlannedFile(file, TrackMergeFileAction.Trash, null));
                continue;
            }

            TrackMergePlannedFile placed = Place(file, directoryPath, baseName);
            planned.Add(claimed.Add(placed.NewRelativePath!)
                ? placed
                : new TrackMergePlannedFile(file, TrackMergeFileAction.Trash, null));
        }

        TrackMergeKind kind = audio.Select(file => file.TrackId).Distinct().Count() > 1
            || video.Select(file => file.TrackId).Distinct().Count() > 1
                ? TrackMergeKind.SameKind
                : TrackMergeKind.AudioAndVideo;
        return new TrackMergeResult(
            TrackMergeStatus.Done,
            new TrackMergePreview(
                target.TrackId,
                kind,
                order,
                target.SourceId,
                directoryPath,
                baseName,
                [.. planned.OrderBy(file => order.FindIndex(song => song.TrackId == file.File.TrackId))
                    .ThenBy(file => file.File.RelativePath, StringComparer.Ordinal)],
                keptAudio?.Id,
                keptVideo?.Id,
                audio.FirstOrDefault()?.Id,
                video.FirstOrDefault()?.Id));
    }

    /// <summary>
    /// Sorts files of one kind from the best to the worst: a video by its resolution first, then every file by its
    /// bitrate, its length (a longer file is complete rather than cut), the number of its tags, its size and its path.
    /// </summary>
    public static IEnumerable<TrackMergeFile> Rank(IEnumerable<TrackMergeFile> files)
    {
        return files
            .OrderByDescending(file => file.Kind == MediaFileKind.Video
                ? (long)(file.Width ?? 0) * (file.Height ?? 0)
                : 0)
            .ThenByDescending(file => file.Bitrate ?? 0)
            .ThenByDescending(file => file.Duration ?? TimeSpan.Zero)
            .ThenByDescending(file => file.TagCount)
            .ThenByDescending(file => file.Size)
            .ThenBy(file => file.RelativePath, StringComparer.Ordinal);
    }

    private static bool TryChoose(TrackMergeFile[] ranked, Guid? chosenId, out TrackMergeFile? chosen)
    {
        chosen = chosenId is { } id ? ranked.FirstOrDefault(file => file.Id == id) : ranked.FirstOrDefault();
        return chosenId is null || chosen is not null;
    }

    /// <summary>
    /// A file at its place in the merged song; it stays where it is if it is there already (also if only the case of
    /// its name differs, which a rename could not change on every file system).
    /// </summary>
    private static TrackMergePlannedFile Place(TrackMergeFile file, string directoryPath, string baseName)
    {
        string path = SongPaths.PathOf(directoryPath, baseName, file.FileName);
        return string.Equals(path, file.RelativePath, StringComparison.OrdinalIgnoreCase)
            ? new TrackMergePlannedFile(file, TrackMergeFileAction.Keep, file.RelativePath)
            : new TrackMergePlannedFile(file, TrackMergeFileAction.Move, path);
    }
}
