namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// What an import does with a song of a playlist.
/// </summary>
/// <param name="Status">Whether the library has it, it is wanted already or it is added as a wanted song.</param>
/// <param name="TrackId">The track of the library, for <see cref="SongImportStatus.InLibrary"/>.</param>
/// <param name="WantedTrackId">The wanted song, for <see cref="SongImportStatus.Wanted"/>; for
/// <see cref="SongImportStatus.Missing"/> the id the new wanted song gets (the same for the same song in one
/// import).</param>
/// <param name="PossibleTrackIds">For a song the library does not have: the similar songs of the library with their
/// score, the most similar first; the admin decides on them.</param>
public sealed record SongResolution(
    SongImportStatus Status,
    Guid? TrackId,
    Guid? WantedTrackId,
    IReadOnlyList<(Guid TrackId, int Score)> PossibleTrackIds);
