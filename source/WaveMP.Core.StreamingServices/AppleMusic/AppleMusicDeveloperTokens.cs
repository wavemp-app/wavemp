using Microsoft.Extensions.Logging;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Data.Entities;

namespace WaveMP.Core.StreamingServices.AppleMusic;

/// <summary>
/// Signs a developer token and keeps it until an hour before it expires or the key changes.
/// </summary>
internal sealed class AppleMusicDeveloperTokens(
    IServiceKeyProvider serviceKeys,
    TimeProvider timeProvider,
    ILogger<AppleMusicDeveloperTokens> logger) : IAppleMusicDeveloperTokens
{
    private readonly Lock _lock = new();
    private (AppleMusicKey Key, AppleMusicDeveloperToken Token)? _kept;

    public async Task<StreamingResult<AppleMusicDeveloperToken>> GetAsync(
        CancellationToken cancellationToken = default)
    {
        ServiceKeyValues? values = await serviceKeys.GetAsync(ExternalService.AppleMusic, cancellationToken);
        if (KeyOf(values) is not { } key)
        {
            return StreamingResult<AppleMusicDeveloperToken>.Failed(StreamingStatus.NotConfigured);
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        lock (_lock)
        {
            if (_kept is { } kept && kept.Key == key && kept.Token.ExpiresAt - now > TimeSpan.FromHours(1))
            {
                return StreamingResult<AppleMusicDeveloperToken>.Done(kept.Token);
            }
        }

        DateTimeOffset expiresAt = now.Add(IAppleMusicDeveloperTokens.Lifetime);
        if (AppleMusicTokenSigner.Sign(key, now, expiresAt) is not { } signed)
        {
            logger.LogWarning("The MusicKit key of Apple Music cannot be read; enter it again in the settings");
            return StreamingResult<AppleMusicDeveloperToken>.Failed(StreamingStatus.NotConfigured);
        }

        AppleMusicDeveloperToken token = new(signed, expiresAt);
        lock (_lock)
        {
            _kept = (key, token);
        }

        return StreamingResult<AppleMusicDeveloperToken>.Done(token);
    }

    /// <summary>
    /// The key of the settings, or <c>null</c> if one of its values is missing.
    /// </summary>
    internal static AppleMusicKey? KeyOf(ServiceKeyValues? values)
    {
        return values?[ServiceKeyField.TeamId] is { } teamId
            && values[ServiceKeyField.KeyId] is { } keyId
            && values[ServiceKeyField.PrivateKey] is { } privateKey
            ? new AppleMusicKey(teamId, keyId, privateKey)
            : null;
    }
}
