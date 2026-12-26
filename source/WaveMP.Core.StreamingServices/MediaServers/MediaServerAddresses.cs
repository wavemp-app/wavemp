using System.Security.Cryptography;
using System.Text;

namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// The addresses of media servers: absolute HTTP or HTTPS addresses without user, query or fragment, also below a path
/// (e.g. behind a reverse proxy). A missing scheme means HTTP, as most servers in a home network have no certificate.
/// Names of the server itself (<c>localhost</c>) and literal addresses that are never a target are no usable address
/// (see <see cref="MediaServerTargets"/>, which checks every connection).
/// </summary>
public static class MediaServerAddresses
{
    /// <summary>
    /// Longest address that is accepted.
    /// </summary>
    public const int MaxLength = 2048;

    /// <summary>
    /// The base address of the server ending with <c>/</c>, or <c>null</c> if the text is no usable address.
    /// </summary>
    public static Uri? Parse(string? text)
    {
        string value = text?.Trim() ?? string.Empty;
        if (value.Length is 0 or > MaxLength)
        {
            return null;
        }

        if (!value.Contains("://", StringComparison.Ordinal))
        {
            value = "http://" + value;
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || uri.UserInfo.Length > 0
            || uri.Query.Length > 0
            || uri.Fragment.Length > 0
            || uri.Host.Length == 0
            || !MediaServerTargets.IsAllowedHost(uri))
        {
            return null;
        }

        string path = uri.AbsolutePath.EndsWith('/') ? uri.AbsolutePath : uri.AbsolutePath + "/";
        return new UriBuilder(uri.Scheme, uri.Host, uri.Port, path).Uri;
    }

    /// <summary>
    /// The short key of a server in the ids of its imported playlists: 16 hexadecimal digits of the SHA-256 of its
    /// kind and its id, the same for the same server.
    /// </summary>
    public static string KeyOf(MediaServerKind kind, string serverId)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{kind}:{serverId}"));
        return Convert.ToHexStringLower(hash.AsSpan(0, 8));
    }

    /// <summary>
    /// The id of a playlist of the server as an imported playlist stores it (see
    /// <see cref="Playlists.Imports.ImportedPlaylistSource"/>).
    /// </summary>
    public static string SourceIdOf(string serverKey, string playlistId)
    {
        return $"{serverKey}:{playlistId}";
    }
}
