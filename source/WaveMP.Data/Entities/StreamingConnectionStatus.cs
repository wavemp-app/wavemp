namespace WaveMP.Data.Entities;

/// <summary>
/// Whether the stored credentials of a connection to a streaming service still work.
/// </summary>
public enum StreamingConnectionStatus
{
    /// <summary>
    /// The connection works.
    /// </summary>
    Active,

    /// <summary>
    /// The service rejected the credentials (e.g. access removed in the account, or the app of the profile changed).
    /// The profile has to connect the service again.
    /// </summary>
    AuthorizationFailed,
}
