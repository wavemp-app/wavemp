using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.OnlineMetadata.Options;
using WaveMP.Data.Entities;

namespace WaveMP.Core.OnlineMetadata.Clients;

/// <summary>
/// Calls <c>POST https://api.acoustid.org/v2/lookup</c> with a form (<c>client</c>, <c>duration</c>,
/// <c>fingerprint</c> or <c>trackid</c>, <c>meta=recordingids</c>, <c>format=json</c>). AcoustID answers errors with
/// 400 and its own code in the content, which is read here. The key never appears in an address or a log.
/// </summary>
internal sealed class AcoustIdClient(
    OnlineRequestSender sender,
    IOptions<ArtistLookupClientOptions> options,
    ILogger<AcoustIdClient> logger) : IAcoustIdClient
{
    /// <summary>
    /// The error code of AcoustID for an unknown or blocked API key.
    /// </summary>
    internal const int InvalidApiKeyError = 4;

    /// <summary>
    /// The address of the lookup.
    /// </summary>
    internal static readonly Uri LookupUrl = new($"https://{OnlineHostAllowlist.AcoustId}/v2/lookup");

    /// <summary>
    /// An AcoustID that no recording has, asked for in tests of an API key.
    /// </summary>
    internal static readonly Guid KeyTestTrack = Guid.Parse("00000000-0000-4000-8000-000000000000");

    public async Task<OnlineResponse<IReadOnlyList<AcoustIdMatch>>> LookUpAsync(
        string fingerprint,
        TimeSpan duration,
        string apiKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(fingerprint))
        {
            return OnlineResponse<IReadOnlyList<AcoustIdMatch>>.Failed(OnlineStatus.Unavailable);
        }

        OnlineResponse<byte[]> response = await sender.SendAsync(
            Request(
                OnlineGate.GenreLookup,
                [
                    new("client", apiKey.Trim()),
                    new("duration", ((int)Math.Round(duration.TotalSeconds)).ToString(CultureInfo.InvariantCulture)),
                    new("fingerprint", fingerprint.Trim()),
                    new("meta", "recordingids"),
                    new("format", "json"),
                ]),
            cancellationToken);
        if (!response.IsFound)
        {
            return OnlineResponse<IReadOnlyList<AcoustIdMatch>>.Failed(response);
        }

        Answer answer = Read(response.Value);
        if (answer.ErrorCode is { } code)
        {
            logger.LogWarning("AcoustID refused the lookup (error {Code})", code);
            return OnlineResponse<IReadOnlyList<AcoustIdMatch>>.Failed(OnlineStatus.Unavailable);
        }

        return answer.Matches is { } matches
            ? OnlineResponse<IReadOnlyList<AcoustIdMatch>>.Found(matches)
            : OnlineResponse<IReadOnlyList<AcoustIdMatch>>.Failed(OnlineStatus.Unavailable);
    }

    public async Task<ServiceKeyTestResult> CheckApiKeyAsync(
        string apiKey,
        CancellationToken cancellationToken = default)
    {
        OnlineResponse<byte[]> response = await sender.SendAsync(
            Request(
                OnlineGate.KeyTest,
                [
                    new("client", apiKey.Trim()),
                    new("trackid", KeyTestTrack.ToString("D")),
                    new("format", "json"),
                ]),
            cancellationToken);
        if (response.Status == OnlineStatus.Rejected)
        {
            return ServiceKeyTestResult.Rejected;
        }

        if (!response.IsFound)
        {
            return ServiceKeyTestResult.Unavailable;
        }

        Answer answer = Read(response.Value);
        return answer.ErrorCode switch
        {
            InvalidApiKeyError => ServiceKeyTestResult.Rejected,
            null when answer.Matches is not null => ServiceKeyTestResult.Working,
            _ => ServiceKeyTestResult.Unavailable,
        };
    }

    private OnlineRequest Request(OnlineGate gate, IReadOnlyList<KeyValuePair<string, string>> form)
    {
        return new OnlineRequest(LookupUrl, gate, options.Value.MaxJsonBytes)
        {
            Lane = OnlineLane.AcoustId,
            Form = form,
            ReadsErrorAnswers = true,
        };
    }

    /// <summary>
    /// The matches of an answer with the status <c>ok</c>, or the code of its error; neither for an answer that
    /// cannot be read.
    /// </summary>
    internal static Answer Read(byte[] content)
    {
        try
        {
            using var document = JsonDocument.Parse(content);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("status", out JsonElement status)
                || status.ValueKind != JsonValueKind.String)
            {
                return new Answer(null, null);
            }

            if (status.GetString() != "ok")
            {
                int code = root.TryGetProperty("error", out JsonElement error)
                    && error.ValueKind == JsonValueKind.Object
                    && error.TryGetProperty("code", out JsonElement value)
                    && value.TryGetInt32(out int number)
                        ? number
                        : 0;
                return new Answer(null, code);
            }

            List<AcoustIdMatch> matches = [];
            if (root.TryGetProperty("results", out JsonElement results) && results.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement result in results.EnumerateArray())
                {
                    if (MatchOf(result) is { } match)
                    {
                        matches.Add(match);
                    }
                }
            }

            return new Answer([.. matches.OrderByDescending(match => match.Score)], null);
        }
        catch (JsonException)
        {
            return new Answer(null, null);
        }
    }

    private static AcoustIdMatch? MatchOf(JsonElement result)
    {
        if (result.ValueKind != JsonValueKind.Object
            || !result.TryGetProperty("score", out JsonElement scoreValue)
            || !scoreValue.TryGetDouble(out double score))
        {
            return null;
        }

        List<Guid> recordings = [];
        if (result.TryGetProperty("recordings", out JsonElement list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement recording in list.EnumerateArray())
            {
                if (recording.ValueKind == JsonValueKind.Object
                    && recording.TryGetProperty("id", out JsonElement id)
                    && id.ValueKind == JsonValueKind.String
                    && Guid.TryParse(id.GetString(), out Guid recordingId)
                    && !recordings.Contains(recordingId))
                {
                    recordings.Add(recordingId);
                }
            }
        }

        return new AcoustIdMatch(Math.Clamp(score, 0, 1), recordings);
    }

    /// <summary>
    /// What an answer of AcoustID says.
    /// </summary>
    internal sealed record Answer(IReadOnlyList<AcoustIdMatch>? Matches, int? ErrorCode);
}
