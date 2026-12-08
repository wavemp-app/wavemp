namespace WaveMP.Service.Dtos;

/// <summary>
/// Whether Apple Music can be used on the web.
/// </summary>
public sealed class AppleMusicStateDto
{
    /// <summary>
    /// True if the server has a MusicKit key, so clients on the web can get a developer token
    /// (GetAppleMusicDeveloperToken). The account of the user is connected in the browser through MusicKit, not on the
    /// server.
    /// </summary>
    public required bool Available { get; init; }
}
