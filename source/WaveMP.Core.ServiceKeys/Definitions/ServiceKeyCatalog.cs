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
    /// Longest API key, token or secret of Last.fm, fanart.tv, AcoustID and Discogs that is accepted.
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
    /// Longest identifier of a developer account or key at Apple (team ID, key ID; Apple uses 10 characters).
    /// </summary>
    public const int MaxAppleIdLength = 32;

    /// <summary>
    /// Longest private key in PEM format that is accepted; the .p8 file of a MusicKit key has about 260 characters.
    /// </summary>
    public const int MaxPrivateKeyLength = 4096;

    /// <summary>
    /// Longest client ID of an OAuth client of Google that is accepted; Google's have about 72 characters.
    /// </summary>
    public const int MaxGoogleClientIdLength = 128;

    /// <summary>
    /// Longest client secret of an OAuth client of Google that is accepted; Google's have about 35 characters.
    /// </summary>
    public const int MaxGoogleClientSecretLength = 128;

    /// <summary>
    /// The services of WaveMP: the API account of Last.fm, which every profile needs to connect Last.fm (also from the
    /// environment variables <see cref="LastFmApiKeyVariable"/> and <see cref="LastFmSharedSecretVariable"/>), the
    /// personal API key of fanart.tv for the artist pictures, the API key of an application at AcoustID and the
    /// personal access token of Discogs for the lookup of missing genres, the MusicKit key of the server for Apple
    /// Music on the web, the OAuth client of the server at Google for the import of the playlists of YouTube Music and
    /// the developer app of each profile at Spotify.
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
        new ServiceKeyDefinition(
            ExternalService.AcoustId,
            ServiceKeyScope.Server,
            [new ServiceKeyFieldDefinition(ServiceKeyField.ApiKey, KeyPattern(), MaxKeyLength)]),
        new ServiceKeyDefinition(
            ExternalService.Discogs,
            ServiceKeyScope.Server,
            [new ServiceKeyFieldDefinition(ServiceKeyField.ApiKey, KeyPattern(), MaxKeyLength)]),
        new ServiceKeyDefinition(
            ExternalService.AppleMusic,
            ServiceKeyScope.Server,
            [
                new ServiceKeyFieldDefinition(ServiceKeyField.TeamId, KeyPattern(), MaxAppleIdLength),
                new ServiceKeyFieldDefinition(ServiceKeyField.KeyId, KeyPattern(), MaxAppleIdLength),
                new ServiceKeyFieldDefinition(ServiceKeyField.PrivateKey, PrivateKeyPattern(), MaxPrivateKeyLength),
            ]),
        new ServiceKeyDefinition(
            ExternalService.YouTube,
            ServiceKeyScope.Server,
            [
                new ServiceKeyFieldDefinition(
                    ServiceKeyField.ClientId,
                    GoogleClientIdPattern(),
                    MaxGoogleClientIdLength),
                new ServiceKeyFieldDefinition(
                    ServiceKeyField.ClientSecret,
                    GoogleClientSecretPattern(),
                    MaxGoogleClientSecretLength),
            ]),
        new ServiceKeyDefinition(
            ExternalService.Spotify,
            ServiceKeyScope.Profile,
            [
                new ServiceKeyFieldDefinition(ServiceKeyField.ClientId, KeyPattern(), MaxKeyLength),
                new ServiceKeyFieldDefinition(ServiceKeyField.ClientSecret, KeyPattern(), MaxKeyLength),
            ]),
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

    /// <summary>
    /// A private key in PEM format (PKCS #8), as Apple delivers it in the .p8 file: the header, Base64 lines and the
    /// footer. Whether it is a usable key shows its test.
    /// </summary>
    [GeneratedRegex(
        @"^-----BEGIN PRIVATE KEY-----\s+[A-Za-z0-9+/=\s]+-----END PRIVATE KEY-----$",
        RegexOptions.CultureInvariant)]
    private static partial Regex PrivateKeyPattern();

    /// <summary>
    /// The client ID of an OAuth client of Google: the project number, a hyphen, letters and digits and
    /// <c>.apps.googleusercontent.com</c>.
    /// </summary>
    [GeneratedRegex(@"^[0-9]+-[A-Za-z0-9]+\.apps\.googleusercontent\.com$", RegexOptions.CultureInvariant)]
    private static partial Regex GoogleClientIdPattern();

    /// <summary>
    /// The client secret of an OAuth client of Google: letters, digits, hyphens and underscores (e.g.
    /// <c>GOCSPX-...</c>); nothing that could change a form or a log line.
    /// </summary>
    [GeneratedRegex("^[A-Za-z0-9_-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex GoogleClientSecretPattern();
}
