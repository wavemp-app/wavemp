namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// What the user enters to connect a media server; never stored as it is.
/// </summary>
/// <param name="Address">The address of the server, e.g. <c>http://192.168.1.10:32400</c> or
/// <c>https://music.example.com/navidrome</c>.</param>
/// <param name="UserName">The user at the server: the user whose playlists are read on Jellyfin and Emby, the account
/// on a Subsonic server; not used by Plex.</param>
/// <param name="Secret">
/// The token of the account (Plex), an API key (Jellyfin, Emby) or the password (Subsonic).
/// </param>
public sealed record MediaServerLogin(string Address, string? UserName, string Secret)
{
    public override string ToString()
    {
        return $"{nameof(MediaServerLogin)} (address, user and secret hidden)";
    }
}
