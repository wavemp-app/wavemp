using WaveMP.Core.StreamingServices.Results;

namespace WaveMP.Core.StreamingServices.AppleMusic;

/// <summary>
/// Issues the developer tokens of Apple Music, signed with the MusicKit key of the server (settings of services).
/// </summary>
public interface IAppleMusicDeveloperTokens
{
    /// <summary>
    /// How long a developer token is valid.
    /// </summary>
    static readonly TimeSpan Lifetime = TimeSpan.FromHours(12);

    /// <summary>
    /// A valid developer token; <see cref="StreamingStatus.NotConfigured"/> without a usable key.
    /// </summary>
    Task<StreamingResult<AppleMusicDeveloperToken>> GetAsync(CancellationToken cancellationToken = default);
}
