using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// What the user enters to connect a media server. The server checks it at the media server and stores it only
/// encrypted; a Subsonic password is not stored at all, only a token of it with a random salt.
/// </summary>
public sealed class ConnectMediaServerDto
{
    /// <summary>
    /// The address of the server as the WaveMP server reaches it, e.g. <c>http://192.168.1.10:32400</c> (Plex),
    /// <c>http://jellyfin:8096</c> or <c>https://music.example.com/navidrome</c>; without scheme, HTTP is used. No
    /// user, query or fragment. Addresses of the home network and the internet are allowed, also other containers in
    /// the Docker network; refused are the server itself (<c>localhost</c>, loopback), link-local addresses (with the
    /// metadata services of clouds), unspecified, multicast, broadcast and reserved addresses, the addresses of the
    /// WaveMP server and of its database. <c>localhost</c> and such literal addresses (e.g. <c>127.0.0.1</c> or
    /// <c>169.254.169.254</c>) are invalid addresses; every other refused target answers like a server that cannot be
    /// reached.
    /// </summary>
    [Required]
    [StringLength(2048)]
    public required string Address { get; init; }

    /// <summary>
    /// Jellyfin and Emby: the name of the user whose playlists are read. Subsonic: the user name. Plex: not used.
    /// </summary>
    [StringLength(256)]
    public string? UserName { get; init; }

    /// <summary>
    /// Plex: the token of the account (X-Plex-Token). Jellyfin and Emby: an API key of the server (Dashboard, API
    /// keys). Subsonic: the password of the user.
    /// </summary>
    [Required]
    [StringLength(1024)]
    public required string Secret { get; init; }
}
