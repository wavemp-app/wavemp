namespace WaveMP.Data.Repositories;

/// <summary>
/// What an import of a library file changed.
/// </summary>
/// <param name="Ratings">Number of tracks that got a rating.</param>
/// <param name="Plays">Number of plays taken over.</param>
/// <param name="DatesAdded">Number of tracks whose date added moved to an earlier date.</param>
public sealed record LibraryImportChange(int Ratings, int Plays, int DatesAdded);
