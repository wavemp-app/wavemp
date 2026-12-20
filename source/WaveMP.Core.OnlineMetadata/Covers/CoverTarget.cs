using WaveMP.Data.Projections;

namespace WaveMP.Core.OnlineMetadata.Covers;

/// <summary>
/// Where a cover from the online search goes: the picture of the album or song it was chosen for. Exactly one of
/// <paramref name="AlbumId"/> and <paramref name="TrackId"/> is set; it owns the cover. The folder of an album cover is
/// found when it is written, so it is empty here; the cover of a song is a picture with the base name of the song next
/// to it (<c>Song.jpg</c>).
/// </summary>
/// <param name="AlbumId">The album of an album cover.</param>
/// <param name="TrackId">The song of a song cover.</param>
/// <param name="SourceId">The media source of the folder of a song.</param>
/// <param name="DirectoryPath">The folder of a song relative to the folder of the source.</param>
/// <param name="BaseName">The name of the picture of a song without extension.</param>
public sealed record CoverTarget(Guid? AlbumId, Guid? TrackId, Guid SourceId, string DirectoryPath, string BaseName)
{
    /// <summary>
    /// The own cover of a song: its picture file with its base name (<c>Song.jpg</c>). The song shows it when its album
    /// has no picture.
    /// </summary>
    public static CoverTarget ForTrack(OnlineTrackRow track)
    {
        return new CoverTarget(null, track.TrackId, track.SourceId, track.DirectoryPath, track.BaseName);
    }

    /// <summary>
    /// The cover of an album.
    /// </summary>
    public static CoverTarget ForAlbum(Guid albumId)
    {
        return new CoverTarget(albumId, null, Guid.Empty, string.Empty, string.Empty);
    }
}
