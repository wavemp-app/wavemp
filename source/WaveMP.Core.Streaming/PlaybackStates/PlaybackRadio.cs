using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Streaming.PlaybackStates;

/// <summary>
/// A radio in the player: what it starts from and, except for the personal radio, the id of its genre, mood, artist,
/// album or track.
/// </summary>
/// <param name="Kind">What the radio starts from.</param>
/// <param name="SeedId">The id of the genre, mood, artist, album or track; <c>null</c> for the personal radio.</param>
public sealed record PlaybackRadio(PlaybackRadioKind Kind, Guid? SeedId = null)
{
    /// <summary>
    /// What the seed of the radio is in the library; <c>null</c> for the personal radio.
    /// </summary>
    public RadioSeedType? SeedType => Kind switch
    {
        PlaybackRadioKind.Genre => RadioSeedType.Genre,
        PlaybackRadioKind.Mood => RadioSeedType.Mood,
        PlaybackRadioKind.Artist => RadioSeedType.Artist,
        PlaybackRadioKind.Album => RadioSeedType.Album,
        PlaybackRadioKind.Track => RadioSeedType.Track,
        _ => null,
    };

    /// <summary>
    /// Whether the radio names what it needs: a known kind and, except for the personal radio, its seed.
    /// </summary>
    public bool IsValid => Enum.IsDefined(Kind) && (Kind == PlaybackRadioKind.Personal || SeedId is not null);

    /// <summary>
    /// The radio as it is kept: the personal radio without a seed.
    /// </summary>
    public PlaybackRadio Normalized()
    {
        return Kind == PlaybackRadioKind.Personal && SeedId is not null ? this with { SeedId = null } : this;
    }
}
