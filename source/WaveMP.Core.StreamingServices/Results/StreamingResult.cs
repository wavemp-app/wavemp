using System.Diagnostics.CodeAnalysis;

namespace WaveMP.Core.StreamingServices.Results;

/// <summary>
/// The result of a request to a streaming service.
/// </summary>
/// <param name="Status">What happened.</param>
/// <param name="Value">The answer of the service; set with <see cref="StreamingStatus.Done"/>.</param>
/// <param name="RetryAfter">With <see cref="StreamingStatus.RateLimited"/>: how long the service asks to wait, if it
/// said so.</param>
public sealed record StreamingResult<T>(StreamingStatus Status, T? Value, TimeSpan? RetryAfter = null)
{
    [MemberNotNullWhen(true, nameof(Value))]
    public bool IsDone => Status == StreamingStatus.Done && Value is not null;

    public static StreamingResult<T> Done(T value)
    {
        return new StreamingResult<T>(StreamingStatus.Done, value);
    }

    public static StreamingResult<T> Failed(StreamingStatus status, TimeSpan? retryAfter = null)
    {
        return new StreamingResult<T>(status, default, retryAfter);
    }

    /// <summary>
    /// The same failure for an answer of another type.
    /// </summary>
    public StreamingResult<TOther> As<TOther>()
    {
        return new StreamingResult<TOther>(Status, default, RetryAfter);
    }
}

/// <summary>
/// The answer of a command that returns nothing.
/// </summary>
public sealed record StreamingDone
{
    public static StreamingDone Instance { get; } = new();
}
