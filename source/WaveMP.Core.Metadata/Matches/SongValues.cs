namespace WaveMP.Core.Metadata.Matches;

/// <summary>
/// What is known of a song for a comparison: of a song of the library, of a wanted song or of a song in an imported
/// playlist.
/// </summary>
/// <param name="Title">The title.</param>
/// <param name="Artists">The names of its artists, or the artists as one text (e.g. "Bob Sinclar feat. K.Flay"),
/// which is split as tags are.</param>
/// <param name="Album">The album; <c>null</c> if unknown.</param>
/// <param name="Duration">The duration; <c>null</c> if unknown.</param>
public sealed record SongValues(string Title, IReadOnlyList<string> Artists, string? Album, TimeSpan? Duration);
