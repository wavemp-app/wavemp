namespace WaveMP.Data.Entities;

/// <summary>
/// Session of a profile, created when the profile is selected. Its id is part of the token, so ending or deleting
/// the session invalidates the token at once. A personal API key has a session of its own as well (see
/// <see cref="Entities.ApiKey"/>).
/// </summary>
public class Session
{
    public Guid Id { get; set; }

    public required Guid UserId { get; set; }

    public User? User { get; set; }

    public required DateTimeOffset CreatedAt { get; set; }

    public required DateTimeOffset ExpiresAt { get; set; }

    /// <summary>
    /// The API key the session belongs to; <c>null</c> for the session of a profile selection.
    /// </summary>
    public ApiKey? ApiKey { get; set; }
}
