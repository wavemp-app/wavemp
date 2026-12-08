namespace WaveMP.Core.StreamingServices.AppleMusic;

/// <summary>
/// A developer token of Apple Music for MusicKit on the web. It is meant for the browser and identifies the server's
/// developer account, not a user; the private key never leaves the server.
/// </summary>
/// <param name="Token">The signed token.</param>
/// <param name="ExpiresAt">When it expires; clients ask for a new one before.</param>
public sealed record AppleMusicDeveloperToken(string Token, DateTimeOffset ExpiresAt)
{
    public override string ToString()
    {
        return $"{nameof(AppleMusicDeveloperToken)} (until {ExpiresAt:O}; token hidden)";
    }
}
