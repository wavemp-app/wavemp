using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// Encrypts the credentials of connected media servers (address, token or key, user) before they are stored, with
/// ASP.NET Core Data Protection (keys in the folder <c>keys</c> of the data folder).
/// </summary>
public interface IMediaServerCredentialProtector
{
    string Protect(MediaServerCredential credential);

    /// <summary>
    /// The credential, or <c>null</c> if it cannot be decrypted (e.g. the keys of the data folder were lost) or read.
    /// </summary>
    MediaServerCredential? Unprotect(string protectedCredential);
}

internal sealed class MediaServerCredentialProtector(IDataProtectionProvider provider)
    : IMediaServerCredentialProtector
{
    /// <summary>
    /// Purpose of the protector; changing it makes all stored credentials unreadable.
    /// </summary>
    public const string Purpose = "WaveMP.StreamingServices.MediaServers.Credentials.v1";

    private readonly IDataProtector _protector = provider.CreateProtector(Purpose);

    public string Protect(MediaServerCredential credential)
    {
        ArgumentNullException.ThrowIfNull(credential);
        return _protector.Protect(JsonSerializer.Serialize(new Stored(
            credential.Kind,
            credential.Address.AbsoluteUri,
            credential.Secret,
            credential.Salt,
            credential.UserName,
            credential.UserId,
            credential.ServerName,
            credential.ServerKey)));
    }

    public MediaServerCredential? Unprotect(string protectedCredential)
    {
        try
        {
            Stored? stored = JsonSerializer.Deserialize<Stored>(_protector.Unprotect(protectedCredential));
            return stored is { Secret.Length: > 0, ServerKey.Length: > 0 }
                && Enum.IsDefined(stored.Kind)
                && MediaServerAddresses.Parse(stored.Address) is { } address
                ? new MediaServerCredential(
                    stored.Kind,
                    address,
                    stored.Secret,
                    stored.Salt,
                    stored.UserName,
                    stored.UserId,
                    stored.ServerName ?? string.Empty,
                    stored.ServerKey)
                : null;
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException or FormatException)
        {
            return null;
        }
    }

    private sealed record Stored(
        MediaServerKind Kind,
        string Address,
        string Secret,
        string? Salt,
        string? UserName,
        string? UserId,
        string? ServerName,
        string ServerKey);
}
