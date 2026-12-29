namespace WaveMP.Data.Projections;

/// <summary>
/// A track without genre with what the lookup of its genre needs.
/// </summary>
/// <param name="TrackId">Id of the track.</param>
/// <param name="Title">Title of the track.</param>
/// <param name="ArtistName">Name of the first artist, or <c>null</c> if unknown.</param>
/// <param name="AlbumTitle">Title of the album, or <c>null</c> for tracks without album.</param>
/// <param name="Duration">Duration of the track, or <c>null</c> if unknown.</param>
/// <param name="RecordingId">The MusicBrainz id of the recording from the tags of the primary audio file as it is
/// stored (not checked), or <c>null</c>.</param>
/// <param name="ArtistMusicBrainzId">The MusicBrainz artist of the first artist, or <c>null</c>.</param>
/// <param name="SourceId">Id of the media source of the primary audio file.</param>
/// <param name="AudioFilePath">Path of the primary audio file relative to the folder of its source.</param>
public sealed record GenreLookupTrackRow(
    Guid TrackId,
    string Title,
    string? ArtistName,
    string? AlbumTitle,
    TimeSpan? Duration,
    string? RecordingId,
    Guid? ArtistMusicBrainzId,
    Guid SourceId,
    string AudioFilePath);
