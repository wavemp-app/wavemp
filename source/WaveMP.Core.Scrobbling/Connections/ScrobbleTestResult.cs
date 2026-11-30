namespace WaveMP.Core.Scrobbling.Connections;

/// <summary>
/// What the test of the connection of a profile to a scrobbling service found.
/// </summary>
public enum ScrobbleTestStatus
{
    /// <summary>
    /// The service is not connected; nothing was tested.
    /// </summary>
    NotConnected,

    /// <summary>
    /// The service accepts the stored access; a connection marked as rejected before works again.
    /// </summary>
    Working,

    /// <summary>
    /// The service no longer accepts the access (e.g. revoked by the user); the connection is marked as rejected and
    /// has to be connected again.
    /// </summary>
    Rejected,

    /// <summary>
    /// The service cannot be reached; the connection stays as it was.
    /// </summary>
    Unavailable,

    /// <summary>
    /// The stored access cannot be decrypted (e.g. the keys of the data folder were lost); the connection is marked as
    /// rejected and has to be connected again.
    /// </summary>
    Unreadable,
}

/// <summary>
/// Result of the test of a connection.
/// </summary>
/// <param name="Status">What the test found.</param>
/// <param name="State">The state of the service afterwards.</param>
public sealed record ScrobbleTestResult(ScrobbleTestStatus Status, ScrobbleServiceState State);
