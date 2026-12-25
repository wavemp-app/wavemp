using WaveMP.Core.Playlists.Imports;
using WaveMP.Data.Entities;

namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// The kinds of self-hosted media servers whose playlists a profile imports.
/// </summary>
public enum MediaServerKind
{
    /// <summary>
    /// Plex Media Server: server address and the token of the account (<c>X-Plex-Token</c>).
    /// </summary>
    Plex,

    /// <summary>
    /// Jellyfin: server address, an API key and the name of the user whose playlists are read.
    /// </summary>
    Jellyfin,

    /// <summary>
    /// Emby, with the same API as Jellyfin: server address, an API key and the name of the user.
    /// </summary>
    Emby,

    /// <summary>
    /// Navidrome and other servers with the Subsonic or OpenSubsonic API: server address, user name and password.
    /// </summary>
    Subsonic,
}

/// <summary>
/// The names of a kind of media server in the other parts of WaveMP.
/// </summary>
public static class MediaServerKinds
{
    /// <summary>
    /// Every kind, in the order the clients show them.
    /// </summary>
    public static IReadOnlyList<MediaServerKind> All { get; } =
        [MediaServerKind.Plex, MediaServerKind.Jellyfin, MediaServerKind.Emby, MediaServerKind.Subsonic];

    /// <summary>
    /// The service of the stored connection.
    /// </summary>
    public static StreamingService ServiceOf(MediaServerKind kind)
    {
        return kind switch
        {
            MediaServerKind.Plex => StreamingService.Plex,
            MediaServerKind.Jellyfin => StreamingService.Jellyfin,
            MediaServerKind.Emby => StreamingService.Emby,
            MediaServerKind.Subsonic => StreamingService.Subsonic,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown media server."),
        };
    }

    /// <summary>
    /// The source of the playlists imported from it.
    /// </summary>
    public static PlaylistSource SourceOf(MediaServerKind kind)
    {
        return kind switch
        {
            MediaServerKind.Plex => PlaylistSource.Plex,
            MediaServerKind.Jellyfin => PlaylistSource.Jellyfin,
            MediaServerKind.Emby => PlaylistSource.Emby,
            MediaServerKind.Subsonic => PlaylistSource.Subsonic,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown media server."),
        };
    }

    /// <summary>
    /// The format of the preview of an import from it.
    /// </summary>
    public static PlaylistFileFormat FormatOf(MediaServerKind kind)
    {
        return kind switch
        {
            MediaServerKind.Plex => PlaylistFileFormat.Plex,
            MediaServerKind.Jellyfin => PlaylistFileFormat.Jellyfin,
            MediaServerKind.Emby => PlaylistFileFormat.Emby,
            MediaServerKind.Subsonic => PlaylistFileFormat.Subsonic,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown media server."),
        };
    }

    /// <summary>
    /// Whether the server names the ratings of its songs for the account: Plex (0 to 10, half stars) and Subsonic (1
    /// to 5 stars). Jellyfin and Emby have no star ratings of songs.
    /// </summary>
    public static bool OffersRatings(MediaServerKind kind)
    {
        return kind is MediaServerKind.Plex or MediaServerKind.Subsonic;
    }

    /// <summary>
    /// Whether the server names how often the account played its songs; all of them do.
    /// </summary>
    public static bool OffersPlayCounts(MediaServerKind kind)
    {
        return Enum.IsDefined(kind);
    }
}
