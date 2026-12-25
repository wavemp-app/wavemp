namespace WaveMP.Core.Users.ApiKeys;

/// <summary>
/// Why a field of a new API key was rejected; the same codes as the validation errors of the REST API.
/// </summary>
public enum ApiKeyValidationCode
{
    /// <summary>
    /// The value is missing or empty (also white space only).
    /// </summary>
    Required,

    /// <summary>
    /// The text is longer than <see cref="ApiKeyValidationError.Max"/> characters.
    /// </summary>
    MaxLength,

    /// <summary>
    /// The list has fewer than <see cref="ApiKeyValidationError.Min"/> entries.
    /// </summary>
    MinItems,

    /// <summary>
    /// The list has an entry more than once.
    /// </summary>
    Duplicate,

    /// <summary>
    /// The text has control characters.
    /// </summary>
    InvalidFormat,

    /// <summary>
    /// A permission the profile may not grant.
    /// </summary>
    InvalidValue,
}
