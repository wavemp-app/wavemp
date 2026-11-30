using System.Text.RegularExpressions;
using WaveMP.Data.Entities;

namespace WaveMP.Core.ServiceKeys.Definitions;

/// <summary>
/// The services whose keys the settings of services keep, in the order the settings show them. A new service is a
/// new definition here, a tester for it (<see cref="Testers.IServiceKeyTester"/>) and its guide in the clients.
/// </summary>
public sealed partial class ServiceKeyCatalog(IReadOnlyList<ServiceKeyDefinition> definitions)
{
    /// <summary>
    /// Longest API key or secret of Last.fm and fanart.tv that is accepted.
    /// </summary>
    public const int MaxKeyLength = 64;

    /// <summary>
    /// Environment variable with the API key of the Last.fm API account.
    /// </summary>
    public const string LastFmApiKeyVariable = "LASTFM_API_KEY";

    /// <summary>
    /// Environment variable with the shared secret of the Last.fm API account.
    /// </summary>
    public const string LastFmSharedSecretVariable = "LASTFM_SHARED_SECRET";

    /// <summary>
    /// The services of WaveMP: the API account of Last.fm, which every profile needs to connect Last.fm (also from the
    /// environment variables <see cref="LastFmApiKeyVariable"/> and <see cref="LastFmSharedSecretVariable"/>), and the
    /// personal API key of fanart.tv for the artist pictures.
    /// </summary>
    public static ServiceKeyCatalog Default { get; } = new(
    [
        new ServiceKeyDefinition(
            ExternalService.LastFm,
            ServiceKeyScope.Server,
            [
                new ServiceKeyFieldDefinition(
                    ServiceKeyField.ApiKey,
                    KeyPattern(),
                    MaxKeyLength,
                    LastFmApiKeyVariable),
                new ServiceKeyFieldDefinition(
                    ServiceKeyField.SharedSecret,
                    KeyPattern(),
                    MaxKeyLength,
                    LastFmSharedSecretVariable),
            ]),
        new ServiceKeyDefinition(
            ExternalService.FanartTv,
            ServiceKeyScope.Server,
            [new ServiceKeyFieldDefinition(ServiceKeyField.ApiKey, KeyPattern(), MaxKeyLength)]),
    ]);

    public IReadOnlyList<ServiceKeyDefinition> Definitions { get; } = definitions;

    public ServiceKeyDefinition? Find(ExternalService service)
    {
        return Definitions.FirstOrDefault(definition => definition.Service == service);
    }

    /// <summary>
    /// The definitions of a scope, in the order of the catalog.
    /// </summary>
    public IReadOnlyList<ServiceKeyDefinition> Of(ServiceKeyScope scope)
    {
        return [.. Definitions.Where(definition => definition.Scope == scope)];
    }

    /// <summary>
    /// An API key or secret: letters (A to Z) and digits only. Keeps anything that could change a request header, a
    /// form or a log line out.
    /// </summary>
    [GeneratedRegex("^[A-Za-z0-9]+$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyPattern();
}
