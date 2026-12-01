using WaveMP.Data.Repositories;

namespace WaveMP.Core.Radio.Stations;

/// <summary>
/// A radio: what it starts from and, except for the personal radio, the id of its genre, mood, artist, album or
/// song.
/// </summary>
public sealed record RadioStation(RadioStationKind Kind, Guid? SeedId = null)
{
    /// <summary>
    /// The personal radio of the profile.
    /// </summary>
    public static RadioStation Personal { get; } = new(RadioStationKind.Personal);

    /// <summary>
    /// What the seed of the station is in the library; <c>null</c> for the personal radio.
    /// </summary>
    public RadioSeedType? SeedType => Kind switch
    {
        RadioStationKind.Genre => RadioSeedType.Genre,
        RadioStationKind.Mood => RadioSeedType.Mood,
        RadioStationKind.Artist => RadioSeedType.Artist,
        RadioStationKind.Album => RadioSeedType.Album,
        RadioStationKind.Track => RadioSeedType.Track,
        _ => null,
    };
}
