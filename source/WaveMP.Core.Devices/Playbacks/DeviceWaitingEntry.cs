using WaveMP.Data.Projections;

namespace WaveMP.Core.Devices.Playbacks;

/// <summary>
/// A song the radio or autoplay of the active device keeps waiting below the live queue.
/// </summary>
/// <param name="Position">Its position among the waiting songs; commands name waiting songs by it.</param>
/// <param name="TrackId">The song.</param>
/// <param name="Track">The song with the favorite and rating of the profile; <c>null</c> if it left the library.
/// </param>
public sealed record DeviceWaitingEntry(int Position, Guid TrackId, TrackRow? Track);
