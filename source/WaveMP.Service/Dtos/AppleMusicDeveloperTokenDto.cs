namespace WaveMP.Service.Dtos;

/// <summary>
/// A developer token of Apple Music for MusicKit on the web (<c>MusicKit.configure</c>). It identifies the developer
/// account of the server, not a user; the user signs in to Apple Music in the browser.
/// </summary>
public sealed class AppleMusicDeveloperTokenDto
{
    public required string Token { get; init; }

    /// <summary>
    /// When it expires; ask for a new one before.
    /// </summary>
    public required DateTimeOffset ExpiresAt { get; init; }
}
