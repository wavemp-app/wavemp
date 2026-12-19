using WaveMP.Data.Repositories;

namespace WaveMP.Core.Merging.Merges;

/// <summary>
/// What a merge does: the song that stays, the files with what happens to each, and the data of the profiles that
/// moves from the songs that go to the song that stays.
/// </summary>
/// <param name="TrackId">The song that stays (the song of the video, otherwise of the audio file it keeps).</param>
/// <param name="Kind">Whether audio and video come together or duplicates of the same kind are merged.</param>
/// <param name="Songs">All songs of the merge, the song that stays first.</param>
/// <param name="SourceId">The media source of the songs.</param>
/// <param name="DirectoryPath">The folder of the merged song relative to the folder of the source.</param>
/// <param name="BaseName">The base name of the merged song.</param>
/// <param name="Files">The files of all songs with what happens to each.</param>
/// <param name="AudioFileId">The audio file the merged song keeps; <c>null</c> without one.</param>
/// <param name="VideoFileId">The video the merged song keeps; <c>null</c> without one.</param>
/// <param name="ProposedAudioFileId">The audio file WaveMP proposes: the best one.</param>
/// <param name="ProposedVideoFileId">The video WaveMP proposes: the best one.</param>
public sealed record TrackMergePreview(
    Guid TrackId,
    TrackMergeKind Kind,
    IReadOnlyList<TrackMergeSong> Songs,
    Guid SourceId,
    string DirectoryPath,
    string BaseName,
    IReadOnlyList<TrackMergePlannedFile> Files,
    Guid? AudioFileId,
    Guid? VideoFileId,
    Guid? ProposedAudioFileId,
    Guid? ProposedVideoFileId)
{
    /// <summary>
    /// The songs that go.
    /// </summary>
    public IEnumerable<TrackMergeSong> MergedSongs => Songs.Where(song => song.TrackId != TrackId);

    /// <summary>
    /// Plays of the songs that go, which move to the song that stays.
    /// </summary>
    public int MovedPlays => MergedSongs.Sum(song => song.Plays);

    /// <summary>
    /// Ratings of the songs that go; a profile that rated the song that stays keeps its rating.
    /// </summary>
    public int MovedRatings => MergedSongs.Sum(song => song.Ratings);

    /// <summary>
    /// Playlist entries of the songs that go, which play the song that stays.
    /// </summary>
    public int MovedPlaylistEntries => MergedSongs.Sum(song => song.PlaylistEntries);

    /// <summary>
    /// Favorites of the songs that go; a profile that has the song that stays as favorite keeps it once.
    /// </summary>
    public int MovedFavorites => MergedSongs.Sum(song => song.Favorites);
}

/// <summary>
/// A file of a merge with what happens to it.
/// </summary>
/// <param name="File">The file.</param>
/// <param name="Action">What happens to it.</param>
/// <param name="NewRelativePath">Its path after the merge relative to the folder of the source; <c>null</c> for a
/// file that goes into the trash.</param>
public sealed record TrackMergePlannedFile(
    TrackMergeFile File,
    TrackMergeFileAction Action,
    string? NewRelativePath);
