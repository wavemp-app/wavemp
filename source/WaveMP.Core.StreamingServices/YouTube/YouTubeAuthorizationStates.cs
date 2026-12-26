using Microsoft.AspNetCore.DataProtection;
using WaveMP.Core.StreamingServices.Authorizations;

namespace WaveMP.Core.StreamingServices.YouTube;

/// <summary>
/// The <c>state</c> of an authorization at Google: it ties the answer of Google to the profile that started it and to
/// its redirect address, and expires. It is encrypted and signed with Data Protection, so a state of another profile or
/// a changed one is refused. The server remembers every authorization it started with the PKCE verifier of its code
/// exchange (in memory), so a state works only once; after a restart of the server the profile starts the
/// authorization again.
/// </summary>
public sealed class YouTubeAuthorizationStates(IDataProtectionProvider provider, TimeProvider timeProvider)
{
    /// <summary>
    /// Purpose of the protector; another one than that of Spotify, so a state of one service never works for the
    /// other.
    /// </summary>
    public const string Purpose = "WaveMP.StreamingServices.YouTube.AuthorizationState.v1";

    /// <summary>
    /// How long an authorization may take, from the start to the answer of Google.
    /// </summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    private readonly AuthorizationStates _states = new(provider.CreateProtector(Purpose), timeProvider, Lifetime);

    /// <summary>
    /// Starts an authorization of the profile with the redirect address: a new state and the PKCE challenge of its
    /// verifier, which stays on the server.
    /// </summary>
    public YouTubeAuthorizationStart Create(Guid userId, string redirectUri)
    {
        string verifier = PkceCodes.CreateVerifier();
        return new YouTubeAuthorizationStart(
            _states.Create(userId, redirectUri, verifier),
            PkceCodes.ChallengeOf(verifier));
    }

    /// <summary>
    /// When a state created now expires.
    /// </summary>
    public DateTimeOffset ExpiresAt()
    {
        return _states.ExpiresAt();
    }

    /// <summary>
    /// Takes the authorization of the state for the answer of Google: its redirect address and PKCE verifier, once;
    /// <c>null</c> if the state was not created by this server (or before its restart), belongs to another profile, was
    /// changed, expired or used already.
    /// </summary>
    public YouTubeAuthorizationAnswer? Take(Guid userId, string state)
    {
        return _states.Take(userId, state) is (string redirectUri, string verifier)
            ? new YouTubeAuthorizationAnswer(redirectUri, verifier)
            : null;
    }
}

/// <summary>
/// A started authorization at Google.
/// </summary>
/// <param name="State">The state for the authorization address.</param>
/// <param name="CodeChallenge">The PKCE challenge (S256) for the authorization address.</param>
public sealed record YouTubeAuthorizationStart(string State, string CodeChallenge);

/// <summary>
/// What the code exchange of an authorization at Google needs. Secret: <see cref="ToString"/> never shows the verifier.
/// </summary>
/// <param name="RedirectUri">The redirect address of the authorization.</param>
/// <param name="CodeVerifier">The PKCE verifier of the authorization.</param>
public sealed record YouTubeAuthorizationAnswer(string RedirectUri, string CodeVerifier)
{
    public override string ToString()
    {
        return $"{nameof(YouTubeAuthorizationAnswer)} ({RedirectUri}; verifier hidden)";
    }
}
