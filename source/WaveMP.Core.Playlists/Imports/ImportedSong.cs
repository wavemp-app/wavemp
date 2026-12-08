namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// A song of an imported playlist, as the file or the client names it.
/// </summary>
/// <param name="Title">The title.</param>
/// <param name="Artists">The artists, one by one or as one text (e.g. "Bob Sinclar feat. K.Flay"); empty if
/// unknown.</param>
/// <param name="Album">The album; <c>null</c> if unknown.</param>
/// <param name="Duration">The duration; <c>null</c> if unknown.</param>
/// <param name="Path">The path or address of the file the playlist names; <c>null</c> without one.</param>
public sealed record ImportedSong(
    string Title,
    IReadOnlyList<string> Artists,
    string? Album = null,
    TimeSpan? Duration = null,
    string? Path = null);
