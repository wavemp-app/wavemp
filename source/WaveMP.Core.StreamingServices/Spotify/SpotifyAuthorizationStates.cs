using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace WaveMP.Core.StreamingServices.Spotify;

/// <summary>
/// The <c>state</c> of an authorization at Spotify: it ties the answer of Spotify to the profile that started it and to
/// its redirect address, and expires. It is encrypted and signed with Data Protection, so the server keeps nothing
/// between the start and the end of an authorization, and a state of another profile or a changed one is refused.
/// </summary>
public sealed class SpotifyAuthorizationStates(IDataProtectionProvider provider, TimeProvider timeProvider)
{
    /// <summary>
    /// Purpose of the protector.
    /// </summary>
    public const string Purpose = "WaveMP.StreamingServices.Spotify.AuthorizationState.v1";

    /// <summary>
    /// How long an authorization may take, from the start to the answer of Spotify.
    /// </summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    private readonly IDataProtector _protector = provider.CreateProtector(Purpose);

    /// <summary>
    /// A new state for the profile and the redirect address.
    /// </summary>
    public string Create(Guid userId, string redirectUri)
    {
        Payload payload = new(
            userId,
            redirectUri,
            timeProvider.GetUtcNow().ToUnixTimeSeconds(),
            Convert.ToHexString(RandomNumberGenerator.GetBytes(16)));
        return _protector.Protect(JsonSerializer.Serialize(payload));
    }

    /// <summary>
    /// When a state created now expires.
    /// </summary>
    public DateTimeOffset ExpiresAt()
    {
        return timeProvider.GetUtcNow().Add(Lifetime);
    }

    /// <summary>
    /// The redirect address of the state, or <c>null</c> if the state was not created by this server, belongs to
    /// another profile, was changed or expired.
    /// </summary>
    public string? Read(Guid userId, string state)
    {
        Payload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<Payload>(_protector.Unprotect(state));
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException or FormatException)
        {
            return null;
        }

        if (payload is null || payload.UserId != userId || string.IsNullOrEmpty(payload.RedirectUri))
        {
            return null;
        }

        var createdAt = DateTimeOffset.FromUnixTimeSeconds(payload.CreatedAt);
        TimeSpan age = timeProvider.GetUtcNow() - createdAt;
        return age >= TimeSpan.Zero - TimeSpan.FromMinutes(1) && age <= Lifetime ? payload.RedirectUri : null;
    }

    private sealed record Payload(Guid UserId, string RedirectUri, long CreatedAt, string Nonce);
}
