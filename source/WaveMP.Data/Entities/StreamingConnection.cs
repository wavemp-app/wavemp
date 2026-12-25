namespace WaveMP.Data.Entities;

/// <summary>
/// The account of a profile at a streaming service whose playback WaveMP controls or whose playlists it imports, or at
/// a media server whose playlists it imports; at most one per profile and service. Removed with its profile. Holds no
/// audio and no library of the service, only what is needed to act for the profile: the encrypted credentials and the
/// name of the account.
/// </summary>
public class StreamingConnection
{
    public Guid Id { get; set; }

    public required Guid UserId { get; set; }

    public User? User { get; set; }

    public required StreamingService Service { get; set; }

    /// <summary>
    /// Name of the account at the service, as the service reports it.
    /// </summary>
    public required string AccountName { get; set; }

    /// <summary>
    /// Whether the account has the subscription the service needs to be controlled (Spotify: Premium), as the service
    /// reported it when the account was connected or tested.
    /// </summary>
    public required bool Premium { get; set; }

    /// <summary>
    /// The credentials (e.g. the refresh token of Spotify and the client ID it belongs to, or the address and the token
    /// of a media server), encrypted with ASP.NET Core Data Protection; never stored in plain text.
    /// </summary>
    public required string ProtectedCredential { get; set; }

    public required StreamingConnectionStatus Status { get; set; }

    /// <summary>
    /// When the account was connected the last time.
    /// </summary>
    public required DateTimeOffset ConnectedAt { get; set; }
}
