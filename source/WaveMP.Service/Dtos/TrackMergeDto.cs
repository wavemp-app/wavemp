namespace WaveMP.Service.Dtos;

/// <summary>
/// What merging songs does (preview) or did. The song that stays keeps its id: the song of the kept video, otherwise
/// of the kept audio file. Its plays, ratings, favorites, playlist entries and queues are joined by those of the songs
/// that go, and so are their lyrics and pictures; the songs that go leave the library. Files the merged song does not
/// keep go into the trash, never deleted.
/// </summary>
public sealed class TrackMergeDto
{
    /// <summary>
    /// Id of the song that stays.
    /// </summary>
    public required Guid TrackId { get; init; }

    /// <summary>
    /// The kind of merge.
    /// </summary>
    public required TrackMergeKindDto Kind { get; init; }

    /// <summary>
    /// All songs of the merge, the song that stays first.
    /// </summary>
    public required IReadOnlyList<TrackMergeSongDto> Tracks { get; init; }

    /// <summary>
    /// The folder of the merged song relative to the folder of the media source, with <c>/</c>.
    /// </summary>
    public required string DirectoryPath { get; init; }

    /// <summary>
    /// The base name all files of the merged song have.
    /// </summary>
    public required string BaseName { get; init; }

    /// <summary>
    /// The files of all songs with what happens to each, by song (the song that stays first) and path.
    /// </summary>
    public required IReadOnlyList<TrackMergeFileDto> Files { get; init; }

    /// <summary>
    /// The audio file the merged song keeps; null without one.
    /// </summary>
    public Guid? AudioFileId { get; init; }

    /// <summary>
    /// The video the merged song keeps; null without one.
    /// </summary>
    public Guid? VideoFileId { get; init; }

    /// <summary>
    /// The audio file WaveMP proposes (the best one by bitrate, length and complete tags); null without one.
    /// </summary>
    public Guid? ProposedAudioFileId { get; init; }

    /// <summary>
    /// The video WaveMP proposes (the best one by resolution, bitrate, length and complete tags); null without one.
    /// </summary>
    public Guid? ProposedVideoFileId { get; init; }

    /// <summary>
    /// Plays of the songs that go in the history of all profiles, which move to the song that stays.
    /// </summary>
    public required int MovedPlayCount { get; init; }

    /// <summary>
    /// Ratings of the songs that go; a profile that rated the song that stays keeps its own rating.
    /// </summary>
    public required int MovedRatingCount { get; init; }

    /// <summary>
    /// Playlist entries of the songs that go, which play the song that stays.
    /// </summary>
    public required int MovedPlaylistEntryCount { get; init; }

    /// <summary>
    /// Favorites of the songs that go; a profile that has the song that stays as favorite keeps it once.
    /// </summary>
    public required int MovedFavoriteCount { get; init; }
}
