using WaveMP.Data.Projections;

namespace WaveMP.Core.Organizing.Automatic;

/// <summary>
/// A song of the queue of automatic organizing and why it waits.
/// </summary>
/// <param name="Entry">The song with its place and the times of the queue.</param>
/// <param name="Wait">Why it waits right now.</param>
public sealed record AutoOrganizeQueueItem(AutoOrganizeEntryRow Entry, AutoOrganizeWait Wait);
