namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// What WaveMP stores, encrypted, to read a media server for a profile.
/// </summary>
/// <param name="Kind">The kind of the server.</param>
/// <param name="Address">The base address of the server, ending with <c>/</c>.</param>
/// <param name="Secret">The token (Plex) or API key (Jellyfin, Emby); for Subsonic the token of the password with
/// <paramref name="Salt"/>, so the password itself is not stored.</param>
/// <param name="Salt">The salt of the Subsonic token; <c>null</c> for the other kinds.</param>
/// <param name="UserName">The user at the server as the server names it; <c>null</c> for Plex.</param>
/// <param name="UserId">The id of the user (Jellyfin, Emby); <c>null</c> for the other kinds.</param>
/// <param name="ServerName">The name of the server as it names itself.</param>
/// <param name="ServerKey">A short key of the server (and for Subsonic of the account) in the ids of the imported
/// playlists, so a playlist of another server never updates them.</param>
public sealed record MediaServerCredential(
    MediaServerKind Kind,
    Uri Address,
    string Secret,
    string? Salt,
    string? UserName,
    string? UserId,
    string ServerName,
    string ServerKey)
{
    public override string ToString()
    {
        return $"{nameof(MediaServerCredential)} ({Kind}, {ServerKey}; address, user and secrets hidden)";
    }
}
