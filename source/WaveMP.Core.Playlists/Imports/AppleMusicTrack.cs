namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// A song of an export of the Apple music app with what the app knows about it.
/// </summary>
/// <param name="Id">Its id within the file ("Track ID").</param>
/// <param name="Song">Title, artist, album, duration and the path of its file.</param>
/// <param name="IsMusic">Whether it is music: podcasts, films, TV shows and lectures are not.</param>
/// <param name="Rating">The rating in stars from 1 to 5; <c>null</c> if the user did not rate the song.</param>
/// <param name="PlayCount">How often it was played.</param>
/// <param name="LastPlayedAt">When it was played for the last time; <c>null</c> if unknown.</param>
/// <param name="AddedAt">When it was added to the library; <c>null</c> if unknown.</param>
internal sealed record AppleMusicTrack(
    long Id,
    ImportedSong Song,
    bool IsMusic,
    int? Rating,
    int PlayCount,
    DateTimeOffset? LastPlayedAt,
    DateTimeOffset? AddedAt);
