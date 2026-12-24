using WaveMP.Data.Entities;

namespace WaveMP.Data.Projections;

/// <summary>
/// A playlist an import of a streaming service created.
/// </summary>
/// <param name="Id">The playlist.</param>
/// <param name="Name">Its name now.</param>
/// <param name="Source">The service it came from.</param>
/// <param name="SourceId">The id of the playlist at the service.</param>
public sealed record LinkedPlaylistRow(Guid Id, string Name, PlaylistSource Source, string SourceId);
