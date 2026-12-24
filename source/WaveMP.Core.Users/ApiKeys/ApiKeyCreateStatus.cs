namespace WaveMP.Core.Users.ApiKeys;

/// <summary>
/// The outcome of creating a personal API key.
/// </summary>
public enum ApiKeyCreateStatus
{
    /// <summary>
    /// The key is created; the result carries it once.
    /// </summary>
    Created,

    /// <summary>
    /// A field is invalid (see <see cref="ApiKeyCreateResult.Error"/>).
    /// </summary>
    Invalid,

    /// <summary>
    /// The profile already has <see cref="ApiKeyLimits.MaxKeysPerProfile"/> keys.
    /// </summary>
    LimitReached,

    /// <summary>
    /// The profile does not exist (any more).
    /// </summary>
    UserNotFound,
}
