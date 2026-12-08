namespace WaveMP.Data.Repositories;

/// <summary>
/// An entry of an imported playlist: a track of the library or a wanted song without file. Exactly one is set.
/// </summary>
/// <param name="TrackId">The track of the library.</param>
/// <param name="WantedTrackId">The wanted song, existing or created with the import.</param>
public sealed record PlaylistImportEntry(Guid? TrackId, Guid? WantedTrackId);
