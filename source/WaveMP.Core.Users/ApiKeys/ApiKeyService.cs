using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Users.ApiKeys;

internal sealed class ApiKeyService(
    IApiKeyRepository keys,
    IUserRepository users,
    TimeProvider timeProvider) : IApiKeyService
{
    public async Task<IReadOnlyList<ApiKeyPermission>?> ListGrantableAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        User? user = await users.FindAsync(userId, cancellationToken);
        return user is null ? null : ApiKeyPermissions.GrantableBy(user);
    }

    public async Task<Page<ApiKeyView>> ListAsync(
        Guid? userId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        Page<ApiKey> page = await keys.ListAsync(userId, offset, limit, cancellationToken);
        return new Page<ApiKeyView>([.. page.Items.Select(ApiKeyView.Of)], page.Offset, page.Limit, page.Total);
    }

    public async Task<ApiKeyView?> GetAsync(
        Guid id,
        Guid? userId = null,
        CancellationToken cancellationToken = default)
    {
        ApiKey? key = await keys.FindAsync(id, cancellationToken);
        return key is null || (userId is { } owner && key.UserId != owner) ? null : ApiKeyView.Of(key);
    }

    public async Task<ApiKeyCreateResult> CreateAsync(
        CreateApiKeyCommand command,
        CancellationToken cancellationToken = default)
    {
        User? user = await users.FindAsync(command.UserId, cancellationToken);
        if (user is null)
        {
            return new ApiKeyCreateResult(ApiKeyCreateStatus.UserNotFound);
        }

        if (ApiKeyRules.ValidateName(command.Name, out string name) is { } nameError)
        {
            return ApiKeyCreateResult.Invalid(nameError);
        }

        if (ApiKeyRules.ValidatePermissions(command.Permissions, user, out IReadOnlyList<ApiKeyPermission> permissions)
            is { } permissionsError)
        {
            return ApiKeyCreateResult.Invalid(permissionsError);
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        string secret = ApiKeySecrets.Generate();
        var id = Guid.CreateVersion7(now);
        Session session = new()
        {
            Id = id,
            UserId = user.Id,
            CreatedAt = now,
            ExpiresAt = ApiKeyLimits.SessionExpiresAt,
        };
        ApiKey key = new()
        {
            Id = id,
            UserId = user.Id,
            Name = name,
            Prefix = ApiKeySecrets.VisiblePart(secret),
            KeyHash = ApiKeySecrets.Hash(secret),
            Permissions = [.. permissions],
            CreatedAt = now,
        };

        try
        {
            if (!await keys.AddAsync(key, session, ApiKeyLimits.MaxKeysPerProfile, cancellationToken))
            {
                return new ApiKeyCreateResult(ApiKeyCreateStatus.LimitReached);
            }
        }
        catch (UserNotFoundException)
        {
            // The profile was deleted in the meantime.
            return new ApiKeyCreateResult(ApiKeyCreateStatus.UserNotFound);
        }

        key.User = user;
        return new ApiKeyCreateResult(ApiKeyCreateStatus.Created, ApiKeyView.Of(key), secret);
    }

    public Task<bool> RevokeAsync(Guid id, Guid? userId = null, CancellationToken cancellationToken = default)
    {
        return keys.DeleteAsync(id, userId, cancellationToken);
    }

    public async Task<ApiKeyIdentity?> AuthenticateAsync(string key, CancellationToken cancellationToken = default)
    {
        if (!ApiKeySecrets.HasValidForm(key))
        {
            return null;
        }

        ApiKey? stored = await keys.FindByHashAsync(ApiKeySecrets.Hash(key), cancellationToken);
        if (stored?.User is not { } user || !ApiKeySecrets.Matches(key, stored.KeyHash))
        {
            return null;
        }

        await keys.TouchAsync(stored.Id, timeProvider.GetUtcNow(), ApiKeyLimits.LastUseInterval, cancellationToken);
        return new ApiKeyIdentity(stored.Id, user, ProfileAccess.Of(user, stored));
    }
}
