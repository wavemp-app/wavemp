namespace WaveMP.Data.Entities;

/// <summary>
/// What the service answered when its keys were tested.
/// </summary>
public enum ServiceKeyTestResult
{
    /// <summary>
    /// The service accepted the keys.
    /// </summary>
    Working,

    /// <summary>
    /// The service rejected the keys (e.g. a wrong or revoked key).
    /// </summary>
    Rejected,

    /// <summary>
    /// The service could not be reached or did not answer clearly; the keys were not checked.
    /// </summary>
    Unavailable,
}
