namespace WaveMP.Core.Merging.Splits;

/// <summary>
/// A split as the admin chose it.
/// </summary>
/// <param name="TrackId">The song to split.</param>
/// <param name="FileIds">The files that become the new song; duplicates count once.</param>
/// <param name="BaseName">The base name of the new song; <c>null</c> or empty for the one WaveMP proposes.</param>
public sealed record TrackSplitRequest(Guid TrackId, IReadOnlyList<Guid> FileIds, string? BaseName = null);
