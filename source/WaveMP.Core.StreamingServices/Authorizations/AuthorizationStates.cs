using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace WaveMP.Core.StreamingServices.Authorizations;

/// <summary>
/// The <c>state</c> of the sign-ins at one service: it ties the answer of the service to the profile that started the
/// sign-in and to its return address. It is encrypted and signed with Data Protection, so a state of another profile
/// or a changed one is refused, and the server remembers every sign-in it started (see
/// <see cref="PendingAuthorizations"/>), so a state works only once, within <paramref name="lifetime"/> and only until
/// the server restarts.
/// </summary>
/// <param name="protector">The protector of the service, with a purpose of its own, so a state of one service never
/// works for another.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="lifetime">How long a sign-in may take, from the start to the answer of the service.</param>
internal sealed class AuthorizationStates(IDataProtector protector, TimeProvider timeProvider, TimeSpan lifetime)
{
    private readonly PendingAuthorizations _pending = new(timeProvider, lifetime);

    /// <summary>
    /// Starts a sign-in of the profile with the return address and, if the service uses PKCE, the verifier of its code
    /// exchange, which stays on the server; returns its state.
    /// </summary>
    public string Create(Guid userId, string redirectUri, string? verifier)
    {
        string nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        Payload payload = new(userId, redirectUri, timeProvider.GetUtcNow().ToUnixTimeSeconds(), nonce);
        string state = protector.Protect(JsonSerializer.Serialize(payload));
        _pending.Add(nonce, userId, verifier);
        return state;
    }

    /// <summary>
    /// When a state created now expires.
    /// </summary>
    public DateTimeOffset ExpiresAt()
    {
        return timeProvider.GetUtcNow().Add(lifetime);
    }

    /// <summary>
    /// Takes the sign-in of the state for the answer of the service, once: its return address and verifier, or
    /// <c>null</c> if the state was not created by this server (or before its restart), belongs to another profile,
    /// was changed, expired or used already.
    /// </summary>
    public (string RedirectUri, string? Verifier)? Take(Guid userId, string state)
    {
        Payload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<Payload>(protector.Unprotect(state));
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException or FormatException)
        {
            return null;
        }

        if (payload is null
            || payload.UserId != userId
            || string.IsNullOrEmpty(payload.RedirectUri)
            || string.IsNullOrEmpty(payload.Nonce))
        {
            return null;
        }

        var createdAt = DateTimeOffset.FromUnixTimeSeconds(payload.CreatedAt);
        TimeSpan age = timeProvider.GetUtcNow() - createdAt;
        bool current = age >= TimeSpan.Zero - TimeSpan.FromMinutes(1) && age <= lifetime;
        return current && _pending.TryTake(payload.Nonce, userId, out string? verifier)
            ? (payload.RedirectUri, verifier)
            : null;
    }

    private sealed record Payload(Guid UserId, string RedirectUri, long CreatedAt, string Nonce);
}
