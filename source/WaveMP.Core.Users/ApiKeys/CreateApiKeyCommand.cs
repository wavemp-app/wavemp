using WaveMP.Data.Entities;

namespace WaveMP.Core.Users.ApiKeys;

/// <summary>
/// Creates a personal API key for a profile.
/// </summary>
/// <param name="UserId">Id of the profile.</param>
/// <param name="Name">Name of the key, 1 to 100 characters without control characters; spaces at its ends are
/// removed.</param>
/// <param name="Permissions">What the key allows, at least one permission the profile may grant (see
/// <see cref="ApiKeyPermissions.GrantableBy"/>); repeated permissions count once.</param>
public sealed record CreateApiKeyCommand(
    Guid UserId,
    string? Name,
    IReadOnlyCollection<ApiKeyPermission>? Permissions);
