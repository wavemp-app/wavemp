namespace WaveMP.Service.RateLimits;

/// <summary>
/// Names and limits of the rate limits per profile (see <see cref="RateLimitRejection"/>). An action takes part with
/// <c>[EnableRateLimiting(...)]</c>; a request over the limit is answered with <c>429</c>, the code
/// <see cref="Dtos.ProblemCodeDto.RequestTooManyRequests"/> and the rest of the window in <c>Retry-After</c>.
/// </summary>
public static class RateLimitPolicies
{
    /// <summary>
    /// Connecting and testing media servers: each request makes the server sign in at an address the profile names,
    /// often in the home network, and may wait up to 30 seconds for it.
    /// </summary>
    public const string MediaServerConnections = "MediaServerConnections";

    /// <summary>
    /// Requests of <see cref="MediaServerConnections"/> a profile may make within <see cref="Window"/>, enough to
    /// correct a typing error a few times.
    /// </summary>
    public const int MediaServerConnectionsPerWindow = 10;

    /// <summary>
    /// The window in which the requests of a profile are counted; a profile over the limit waits at most this long.
    /// </summary>
    public static TimeSpan Window { get; } = TimeSpan.FromMinutes(1);
}
