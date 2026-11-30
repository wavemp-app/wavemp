namespace WaveMP.Data.Projections;

/// <summary>
/// A cover kept in the data folder (see <see cref="Entities.OnlineCover"/>).
/// </summary>
/// <param name="Id">Id of the cover.</param>
/// <param name="AlbumId">The album of an album cover.</param>
/// <param name="TrackId">The track of a track cover.</param>
/// <param name="FileName">Name of the picture in the folder of the online covers.</param>
public sealed record StoredCoverRow(Guid Id, Guid? AlbumId, Guid? TrackId, string FileName);
