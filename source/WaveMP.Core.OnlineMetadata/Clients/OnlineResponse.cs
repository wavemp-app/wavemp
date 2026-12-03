using System.Diagnostics.CodeAnalysis;

namespace WaveMP.Core.OnlineMetadata.Clients;

/// <summary>
/// The answer of an online service: the content, or why there is none.
/// </summary>
/// <param name="Status">The kind of answer.</param>
/// <param name="Value">The content; only with <see cref="OnlineStatus.Found"/>.</param>
public sealed record OnlineResponse<T>(OnlineStatus Status, T? Value)
{
    [MemberNotNullWhen(true, nameof(Value))]
    public bool IsFound => Status == OnlineStatus.Found && Value is not null;

    /// <summary>
    /// How long the host of the service still limits the requests, measured when the answer was made (the rest of its
    /// block, see <see cref="OnlineRateLimits"/>); only with <see cref="OnlineStatus.RateLimited"/>, <c>null</c> if
    /// unknown.
    /// </summary>
    public TimeSpan? RetryAfter { get; init; }

    public static OnlineResponse<T> Found(T value)
    {
        return new OnlineResponse<T>(OnlineStatus.Found, value);
    }

    public static OnlineResponse<T> Failed(OnlineStatus status)
    {
        return new OnlineResponse<T>(status, default);
    }

    /// <summary>
    /// The answer of a host that limits the requests for another <paramref name="retryAfter"/>.
    /// </summary>
    public static OnlineResponse<T> RateLimited(TimeSpan retryAfter)
    {
        return new OnlineResponse<T>(OnlineStatus.RateLimited, default) { RetryAfter = retryAfter };
    }

    /// <summary>
    /// The failure of an answer of another type, with the same status and wait.
    /// </summary>
    public static OnlineResponse<T> Failed<TOther>(OnlineResponse<TOther> failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return new OnlineResponse<T>(failure.Status, default) { RetryAfter = failure.RetryAfter };
    }
}
