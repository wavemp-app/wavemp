using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace WaveMP.Core.StreamingServices.Spotify;

/// <summary>
/// Encrypts the credentials of connected Spotify accounts before they are stored, with ASP.NET Core Data Protection
/// (keys in the folder <c>keys</c> of the data folder).
/// </summary>
public interface ISpotifyCredentialProtector
{
    string Protect(SpotifyCredential credential);

    /// <summary>
    /// The credential, or <c>null</c> if it cannot be decrypted (e.g. the keys of the data folder were lost) or read.
    /// </summary>
    SpotifyCredential? Unprotect(string protectedCredential);
}

internal sealed class SpotifyCredentialProtector(IDataProtectionProvider provider) : ISpotifyCredentialProtector
{
    /// <summary>
    /// Purpose of the protector; changing it makes all stored credentials unreadable.
    /// </summary>
    public const string Purpose = "WaveMP.StreamingServices.Spotify.Credentials.v1";

    private readonly IDataProtector _protector = provider.CreateProtector(Purpose);

    public string Protect(SpotifyCredential credential)
    {
        return _protector.Protect(JsonSerializer.Serialize(new Stored(credential.ClientId, credential.RefreshToken)));
    }

    public SpotifyCredential? Unprotect(string protectedCredential)
    {
        try
        {
            Stored? stored = JsonSerializer.Deserialize<Stored>(_protector.Unprotect(protectedCredential));
            return stored is { ClientId.Length: > 0, RefreshToken.Length: > 0 }
                ? new SpotifyCredential(stored.ClientId, stored.RefreshToken)
                : null;
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException or FormatException)
        {
            return null;
        }
    }

    private sealed record Stored(string ClientId, string RefreshToken);
}
