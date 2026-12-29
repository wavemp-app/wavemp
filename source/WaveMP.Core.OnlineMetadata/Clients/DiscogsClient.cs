using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.OnlineMetadata.Options;
using WaveMP.Data.Entities;

namespace WaveMP.Core.OnlineMetadata.Clients;

/// <summary>
/// Calls <c>GET https://api.discogs.com/database/search</c> and <c>GET https://api.discogs.com/oauth/identity</c> with
/// the header <c>Authorization: Discogs token=…</c>. The answer is read leniently: entries without genre and style
/// are skipped.
/// </summary>
internal sealed class DiscogsClient(
    OnlineRequestSender sender,
    IOptions<ArtistLookupClientOptions> options,
    ILogger<DiscogsClient> logger) : IDiscogsClient
{
    /// <summary>
    /// The header of the token.
    /// </summary>
    internal const string AuthorizationHeader = "Authorization";

    /// <summary>
    /// Results asked for per search.
    /// </summary>
    internal const int SearchLimit = 5;

    public async Task<OnlineResponse<IReadOnlyList<DiscogsRelease>>> SearchReleasesAsync(
        string artist,
        string title,
        string? album,
        string token,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return OnlineResponse<IReadOnlyList<DiscogsRelease>>.Failed(OnlineStatus.Unavailable);
        }

        OnlineResponse<byte[]> response = await sender.SendAsync(
            Request(SearchUrl(artist, title, album), OnlineGate.GenreLookup, token),
            cancellationToken);
        if (response.Status == OnlineStatus.NotFound)
        {
            return OnlineResponse<IReadOnlyList<DiscogsRelease>>.Found([]);
        }

        if (!response.IsFound)
        {
            return OnlineResponse<IReadOnlyList<DiscogsRelease>>.Failed(response);
        }

        if (Read(response.Value) is not { } releases)
        {
            logger.LogWarning("The answer of Discogs cannot be read");
            return OnlineResponse<IReadOnlyList<DiscogsRelease>>.Failed(OnlineStatus.Unavailable);
        }

        return OnlineResponse<IReadOnlyList<DiscogsRelease>>.Found(releases);
    }

    public async Task<ServiceKeyTestResult> CheckTokenAsync(
        string token,
        CancellationToken cancellationToken = default)
    {
        OnlineResponse<byte[]> response = await sender.SendAsync(
            Request(new Uri($"https://{OnlineHostAllowlist.Discogs}/oauth/identity"), OnlineGate.KeyTest, token),
            cancellationToken);
        return response.Status switch
        {
            OnlineStatus.Found => ServiceKeyTestResult.Working,
            OnlineStatus.Rejected => ServiceKeyTestResult.Rejected,
            _ => ServiceKeyTestResult.Unavailable,
        };
    }

    /// <summary>
    /// The address of a search of releases by artist, track and, if known, album.
    /// </summary>
    internal static Uri SearchUrl(string artist, string title, string? album)
    {
        string url = string.Create(
            CultureInfo.InvariantCulture,
            $"https://{OnlineHostAllowlist.Discogs}/database/search?type=release"
            + $"&artist={Uri.EscapeDataString(artist.Trim())}&track={Uri.EscapeDataString(title.Trim())}"
            + $"&per_page={SearchLimit}");
        if (!string.IsNullOrWhiteSpace(album))
        {
            url += "&release_title=" + Uri.EscapeDataString(album.Trim());
        }

        return new Uri(url);
    }

    /// <summary>
    /// The releases of an answer with a genre or style, in their order; <c>null</c> if it cannot be read.
    /// </summary>
    internal static IReadOnlyList<DiscogsRelease>? Read(byte[] content)
    {
        try
        {
            using var document = JsonDocument.Parse(content);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("results", out JsonElement results)
                || results.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            return
            [
                .. results.EnumerateArray()
                    .Where(result => result.ValueKind == JsonValueKind.Object)
                    .Select(result => new DiscogsRelease(Texts(result, "genre"), Texts(result, "style")))
                    .Where(release => release.Genres.Count > 0 || release.Styles.Count > 0),
            ];
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IReadOnlyList<string> Texts(JsonElement result, string name)
    {
        if (!result.TryGetProperty(name, out JsonElement values) || values.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return
        [
            .. values.EnumerateArray()
                .Where(value => value.ValueKind == JsonValueKind.String)
                .Select(value => value.GetString()!.Trim())
                .Where(value => value.Length > 0)
                .Distinct(StringComparer.Ordinal),
        ];
    }

    private OnlineRequest Request(Uri url, OnlineGate gate, string token)
    {
        return new OnlineRequest(url, gate, options.Value.MaxJsonBytes)
        {
            Lane = OnlineLane.Discogs,
            Headers = [new KeyValuePair<string, string>(AuthorizationHeader, "Discogs token=" + token.Trim())],
        };
    }
}
