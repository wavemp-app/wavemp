using WaveMP.Data.Entities;

namespace WaveMP.Core.Users.ApiKeys;

/// <summary>
/// Limits of the personal API keys.
/// </summary>
public static class ApiKeyLimits
{
    /// <summary>
    /// Most keys a profile has at the same time.
    /// </summary>
    public const int MaxKeysPerProfile = 50;

    /// <summary>
    /// Longest name of a key.
    /// </summary>
    public const int NameMaxLength = ApiKey.NameMaxLength;

    /// <summary>
    /// Most permissions of a key: each permission once.
    /// </summary>
    public const int MaxPermissions = 5;

    /// <summary>
    /// How often the last use of a key is written at most.
    /// </summary>
    public static readonly TimeSpan LastUseInterval = TimeSpan.FromMinutes(1);

    /// <summary>
    /// When the session of a key expires: never in practice, a key ends only when it is revoked. A fixed date instead
    /// of the largest value, which the database would store as <c>infinity</c>.
    /// </summary>
    public static readonly DateTimeOffset SessionExpiresAt = new(9999, 1, 1, 0, 0, 0, TimeSpan.Zero);
}
