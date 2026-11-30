namespace WaveMP.Core.ServiceKeys.States;

/// <summary>
/// Why the keys of a service failed.
/// </summary>
public enum ServiceKeyFailure
{
    /// <summary>
    /// The service rejected the keys.
    /// </summary>
    Rejected,

    /// <summary>
    /// The service could not be reached during the test.
    /// </summary>
    Unavailable,

    /// <summary>
    /// The stored keys cannot be decrypted, e.g. because the keys folder of the data folder was lost; they have to be
    /// entered again.
    /// </summary>
    Unreadable,
}
