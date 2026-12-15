namespace WaveMP.Service.Dtos;

/// <summary>
/// A song the radio or autoplay of the active device keeps waiting below the live queue.
/// </summary>
public sealed class DeviceWaitingEntryDto
{
    /// <summary>
    /// Its position among the waiting songs; PlayWaitingEntry and RemoveWaitingEntry name it as <c>index</c>.
    /// </summary>
    public required int Position { get; init; }

    /// <summary>
    /// Id of the song.
    /// </summary>
    public required Guid TrackId { get; init; }

    /// <summary>
    /// The song with the favorite and rating of the profile; null if it left the library.
    /// </summary>
    public required TrackDto? Track { get; init; }
}
