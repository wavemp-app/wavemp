namespace WaveMP.Core.StreamingServices.MediaServers.Models;

/// <summary>
/// The server and the account a sign-in or a test found.
/// </summary>
/// <param name="ServerName">The name of the server as it names itself.</param>
/// <param name="ServerId">The id of the server (Plex: its machine identifier, Jellyfin and Emby: its id); for
/// Subsonic, which names none, its address and the user.</param>
/// <param name="UserName">The user at the server; <c>null</c> for Plex.</param>
/// <param name="UserId">The id of the user (Jellyfin, Emby).</param>
/// <param name="Secret">What is stored to read the server (see <see cref="MediaServerCredential.Secret"/>).</param>
/// <param name="Salt">The salt of the Subsonic token.</param>
public sealed record MediaServerIdentity(
    string ServerName,
    string ServerId,
    string? UserName,
    string? UserId,
    string Secret,
    string? Salt = null)
{
    public override string ToString()
    {
        return $"{nameof(MediaServerIdentity)} (server, user and secrets hidden)";
    }
}
