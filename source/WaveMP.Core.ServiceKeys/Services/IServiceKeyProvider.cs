using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Data.Entities;

namespace WaveMP.Core.ServiceKeys.Services;

/// <summary>
/// The keys of the server for the features that use them (e.g. the Last.fm client, the artist picture lookup): the
/// environment first, then the settings of services. Keeps the decrypted keys of the settings in memory until they
/// change.
/// </summary>
public interface IServiceKeyProvider
{
    /// <summary>
    /// The complete keys of the server for the service, or <c>null</c> if none are set or the stored ones cannot be
    /// read.
    /// </summary>
    Task<ServiceKeyValues?> GetAsync(ExternalService service, CancellationToken cancellationToken = default);

    /// <summary>
    /// The complete keys of the profile for a service of profiles (e.g. its developer app at Spotify), or <c>null</c>
    /// if none are set or the stored ones cannot be read. Not kept in memory: features ask for them rarely.
    /// </summary>
    Task<ServiceKeyValues?> GetForProfileAsync(
        Guid userId,
        ExternalService service,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Forgets the keys kept in memory, after they were changed.
    /// </summary>
    void Invalidate(ExternalService service);
}
