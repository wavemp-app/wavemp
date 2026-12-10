namespace WaveMP.Core.Recaps.Statistics;

/// <summary>
/// The days of a period of the statistics.
/// </summary>
/// <param name="From">First day; <c>null</c> from the first play on.</param>
/// <param name="To">Last day.</param>
public sealed record RecapRange(DateOnly? From, DateOnly To);
