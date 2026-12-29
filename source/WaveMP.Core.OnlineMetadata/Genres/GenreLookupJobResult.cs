namespace WaveMP.Core.OnlineMetadata.Genres;

/// <summary>
/// Result of a run of the lookup of genres, stored as JSON with the run.
/// </summary>
/// <param name="TracksChecked">Tracks looked up.</param>
/// <param name="Proposed">Tracks with a new proposal.</param>
/// <param name="Applied">Tracks whose genre was written at once (setting "apply automatically").</param>
/// <param name="NotFound">Tracks no service knows a genre for.</param>
/// <param name="Incomplete">Tracks for which an optional service could not be asked; they are looked up again.</param>
/// <param name="Stopped">The run stopped early because the lookup was switched off.</param>
public sealed record GenreLookupJobResult(
    int TracksChecked,
    int Proposed,
    int Applied,
    int NotFound,
    int Incomplete,
    bool Stopped);
