using System.ComponentModel.DataAnnotations;
using WaveMP.Core.Radio.Selections;
using WaveMP.Service.Controllers;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Asks for the next songs of a radio.
/// </summary>
public sealed class RadioRequestDto
{
    /// <summary>
    /// The radio.
    /// </summary>
    [Required]
    public required RadioStationDto Station { get; init; }

    /// <summary>
    /// The songs the radio played so far, the oldest first, at most 500 (of a longer radio its last songs). They do not
    /// come again while other songs are left; the songs of the radio the user marked as favorite in the meantime make
    /// similar songs come more often. Unknown ids are skipped.
    /// </summary>
    [MaxLength(RadioLimits.MaxPlayedTracks)]
    public IReadOnlyList<Guid>? PlayedTrackIds { get; init; }

    /// <summary>
    /// The songs of the radio the user skipped, at most 500: songs of their artists come less often.
    /// </summary>
    [MaxLength(RadioLimits.MaxSkippedTracks)]
    public IReadOnlyList<Guid>? SkippedTrackIds { get; init; }

    /// <summary>
    /// Further songs that must not be chosen, at most 500, e.g. the songs that already wait in the queue of the client.
    /// </summary>
    [MaxLength(RadioLimits.MaxExcludedTracks)]
    public IReadOnlyList<Guid>? ExcludedTrackIds { get; init; }

    /// <summary>
    /// Number of songs wanted, from 1 to 100; 10 if missing.
    /// </summary>
    [Range(1, RadioLimits.MaxCount)]
    public int? Count { get; init; }

    /// <summary>
    /// The audio formats the client plays, 1 to 20, as for GetTrackPlayback: they decide the playback of each song.
    /// </summary>
    [Required]
    [Length(1, TrackStreamsController.MaxAudioFormats)]
    public required IReadOnlyList<AudioFormatDto> AudioFormats { get; init; }
}
