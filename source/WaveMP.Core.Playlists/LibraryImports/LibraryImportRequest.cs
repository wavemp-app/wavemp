namespace WaveMP.Core.Playlists.LibraryImports;

/// <summary>
/// A library file a profile imports.
/// </summary>
/// <param name="UserId">The profile that gets the playlists, ratings and plays.</param>
/// <param name="MayChangeDatesAdded">Whether the profile may change the dates added of the songs, which belong to the
/// library and not to a profile: only admins.</param>
/// <param name="Content">The file as it was uploaded.</param>
public sealed record LibraryImportRequest(Guid UserId, bool MayChangeDatesAdded, byte[] Content);
