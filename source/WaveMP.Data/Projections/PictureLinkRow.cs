namespace WaveMP.Data.Projections;

/// <summary>
/// A picture file the library links to an album, a song or an artist; exactly one of the ids is set.
/// </summary>
/// <param name="MediaFileId">Id of the picture file.</param>
/// <param name="AlbumId">The album the picture file is the cover of.</param>
/// <param name="TrackId">The song the picture file (with its base name) is the cover of.</param>
/// <param name="ArtistId">The artist the picture file is the picture of.</param>
/// <param name="IsPrimary">The best picture of its album or song.</param>
public sealed record PictureLinkRow(Guid MediaFileId, Guid? AlbumId, Guid? TrackId, Guid? ArtistId, bool IsPrimary);
