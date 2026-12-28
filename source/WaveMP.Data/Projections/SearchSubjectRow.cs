namespace WaveMP.Data.Projections;

/// <summary>
/// What a song, an album or a wanted song is searched by on other services: its title and its (first) artist.
/// </summary>
/// <param name="Title">Title of the song or the album.</param>
/// <param name="Artist">Name of the first artist of the song, of the album artist or the artists of a wanted song as
/// imported; <c>null</c> if unknown or, for a compilation, left out.</param>
public sealed record SearchSubjectRow(string Title, string? Artist);
