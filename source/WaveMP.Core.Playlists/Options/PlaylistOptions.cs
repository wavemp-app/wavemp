using WaveMP.Core.Settings.Paths;

namespace WaveMP.Core.Playlists.Options;

/// <summary>
/// Settings of the playlists (configuration section <c>Playlists</c>, e.g. <c>Playlists__MaxEntries</c>). Uploaded
/// covers lie in the folder <c>playlists</c> of the data folder (see <see cref="DataPaths"/>).
/// </summary>
public sealed class PlaylistOptions
{
    public const string SectionName = "Playlists";
    public const string FolderName = "playlists";

    /// <summary>
    /// Absolute path of the folder of the uploaded covers, set from the data folder.
    /// </summary>
    public string RootPath { get; set; } = DataPaths.DefaultDataPath + "/" + FolderName;

    /// <summary>
    /// Largest number of entries of a playlist.
    /// </summary>
    public int MaxEntries { get; set; } = 10_000;

    /// <summary>
    /// Largest playlist file an import reads, in bytes (an export of a large library of the Apple music app has some
    /// tens of megabytes).
    /// </summary>
    public long MaxImportFileBytes { get; set; } = 64 * 1024 * 1024;

    /// <summary>
    /// Largest number of playlists of one import.
    /// </summary>
    public int MaxImportPlaylists { get; set; } = 500;

    /// <summary>
    /// Largest number of songs of all playlists of one import.
    /// </summary>
    public int MaxImportSongs { get; set; } = 100_000;

    /// <summary>
    /// Largest number of songs of a library file an import reads (see
    /// <see cref="LibraryImports.ILibraryImportService"/>); the file itself may have
    /// <see cref="MaxImportFileBytes"/> at most. Its playlists are limited like an import of playlists: playlists
    /// beyond <see cref="MaxImportPlaylists"/> playlists or <see cref="MaxImportSongs"/> songs are left out.
    /// </summary>
    public int MaxLibraryImportSongs { get; set; } = 200_000;

    /// <summary>
    /// Largest number of plays of all songs an import of a library file takes over.
    /// </summary>
    public int MaxLibraryImportPlays { get; set; } = 2_000_000;

    /// <summary>
    /// How many of the songs the library does not have the summary of an import of a library file names; it counts
    /// all of them.
    /// </summary>
    public int MaxListedUnmatchedSongs { get; set; } = 200;

    /// <summary>
    /// Largest uploaded cover in bytes.
    /// </summary>
    public long MaxCoverBytes { get; set; } = 10 * 1024 * 1024;

    /// <summary>
    /// How many entries from the start of a playlist are searched for covers of its tracks.
    /// </summary>
    public int CoverScanEntries { get; set; } = 100;

    /// <summary>
    /// How many covers of its tracks a playlist without an own cover names at most: clients show the first four as a
    /// 2x2 grid and let the others take turns in its tiles.
    /// </summary>
    public int CoverCount { get; set; } = 12;

    /// <summary>
    /// How many tracks the list of the recently played tracks holds at most.
    /// </summary>
    public int RecentlyPlayedMaxTracks { get; set; } = 100;
}
