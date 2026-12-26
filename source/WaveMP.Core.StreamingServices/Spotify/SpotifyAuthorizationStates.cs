using Microsoft.AspNetCore.DataProtection;
using WaveMP.Core.StreamingServices.Authorizations;

namespace WaveMP.Core.StreamingServices.Spotify;

/// <summary>
/// The <c>state</c> of an authorization at Spotify: it ties the answer of Spotify to the profile that started it and to
/// its redirect address, and expires. It is encrypted and signed with Data Protection, so a state of another profile or
/// a changed one is refused. The server remembers every authorization it started (in memory), so a state works only
/// once; after a restart of the server the profile starts the authorization again.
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

    private readonly AuthorizationStates _states = new(provider.CreateProtector(Purpose), timeProvider, Lifetime);

    /// <summary>
    /// Starts an authorization of the profile with the redirect address and returns its new state.
    /// </summary>
    public string Create(Guid userId, string redirectUri)
    {
        return _states.Create(userId, redirectUri, verifier: null);
    }

    /// <summary>
    /// When a state created now expires.
    /// </summary>
    public DateTimeOffset ExpiresAt()
    {
        return _states.ExpiresAt();
    }

    /// <summary>
    /// Takes the authorization of the state for the answer of Spotify, once: its redirect address, or <c>null</c> if
    /// the state was not created by this server (or before its restart), belongs to another profile, was changed,
    /// expired or used already.
    /// </summary>
    public string? Take(Guid userId, string state)
    {
        return _states.Take(userId, state)?.RedirectUri;
    }
}
