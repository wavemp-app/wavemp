namespace WaveMP.Core.Users.Users;

/// <summary>
/// Work of another area before a profile is deleted, for what the removal of its rows by cascade cannot do, e.g.
/// revoking the access a connected account of the profile granted at its service. Runs once the profile may be
/// deleted (it exists and is not the built-in admin), as best effort: a failure is logged and never stops the
/// deletion.
/// </summary>
public interface IProfileDeletionStep
{
    Task BeforeDeleteAsync(Guid userId, CancellationToken cancellationToken = default);
}
