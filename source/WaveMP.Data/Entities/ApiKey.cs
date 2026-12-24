namespace WaveMP.Data.Entities;

/// <summary>
/// A personal API key of a profile, for external tools (e.g. scripts or automations) that use the API without a
/// profile selection. The key itself is shown once when it is created; only its SHA-256 hash is stored. Every key has
/// a session of its own with the same id (<see cref="Session"/>), so everything that is bound to a session (signed
/// media URLs, tickets of the real-time connection) works with a key as well and ends when the key is revoked.
/// Revoking the key deletes its session, and the database removes the key with it; deleting the profile removes both.
/// </summary>
public class ApiKey
{
    /// <summary>
    /// Longest name of a key.
    /// </summary>
    public const int NameMaxLength = 100;

    /// <summary>
    /// Longest start of a key that is kept to recognize it.
    /// </summary>
    public const int PrefixMaxLength = 16;

    /// <summary>
    /// Length of a SHA-256 hash as hex.
    /// </summary>
    public const int HashLength = 64;

    /// <summary>
    /// Id of the key, the same as the id of its session.
    /// </summary>
    public Guid Id { get; set; }

    public Session? Session { get; set; }

    public required Guid UserId { get; set; }

    public User? User { get; set; }

    /// <summary>
    /// The name the profile gave the key, e.g. the tool that uses it.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// The first characters of the key, shown to recognize it; not enough to use it.
    /// </summary>
    public required string Prefix { get; set; }

    /// <summary>
    /// SHA-256 of the key as lower-case hex; finds the key of a request. The key is random and long, so a fast hash is
    /// enough.
    /// </summary>
    public required string KeyHash { get; set; }

    /// <summary>
    /// What the key allows, as granted when it was created.
    /// </summary>
    public List<ApiKeyPermission> Permissions { get; set; } = [];

    public required DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// When the key was used the last time; <c>null</c> if it was never used. Written at most once a minute.
    /// </summary>
    public DateTimeOffset? LastUsedAt { get; set; }
}
