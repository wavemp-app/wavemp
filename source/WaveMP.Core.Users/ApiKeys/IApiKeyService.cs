using WaveMP.Data.Entities;
using WaveMP.Data.Queries;

namespace WaveMP.Core.Users.ApiKeys;

/// <summary>
/// The personal API keys of the profiles: external tools use the API with a key instead of a profile selection. Each
/// profile creates, lists and revokes its own keys; the admin sees and revokes the keys of all profiles. A key is
/// returned once when it is created; only its hash is stored.
/// </summary>
public interface IApiKeyService
{
    /// <summary>
    /// The permissions the profile may grant its keys (see <see cref="ApiKeyPermissions.GrantableBy"/>); <c>null</c>
    /// if the profile does not exist.
    /// </summary>
    Task<IReadOnlyList<ApiKeyPermission>?> ListGrantableAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// One page of the keys of the profile, or of all profiles without <paramref name="userId"/>: by name of the
    /// profile, then the newest first.
    /// </summary>
    Task<Page<ApiKeyView>> ListAsync(
        Guid? userId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// A key, only of <paramref name="userId"/> if it is given; <c>null</c> if there is no such key.
    /// </summary>
    Task<ApiKeyView?> GetAsync(Guid id, Guid? userId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a key with its own session. The result carries the key this once.
    /// </summary>
    Task<ApiKeyCreateResult> CreateAsync(CreateApiKeyCommand command, CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes a key, only of <paramref name="userId"/> if it is given: requests with it are rejected at once, and
    /// the media URLs and tickets of the real-time connection issued to it end. Returns <c>false</c> if there is no
    /// such key.
    /// </summary>
    Task<bool> RevokeAsync(Guid id, Guid? userId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Finds the profile of a request with the key and records the use of the key (at most once a minute, see
    /// <see cref="ApiKeyLimits.LastUseInterval"/>); <c>null</c> for an unknown or revoked key.
    /// </summary>
    Task<ApiKeyIdentity?> AuthenticateAsync(string key, CancellationToken cancellationToken = default);
}
