using WaveMP.Data.Projections;

namespace WaveMP.Core.Radio.Services;

/// <summary>
/// The radios of the profiles: endless music that the server chooses while it plays, following the settings of the
/// profile, and the genres, moods and artists offered as radios.
/// </summary>
public interface IRadioService
{
    /// <summary>
    /// The next songs of the radio for the user.
    /// </summary>
    Task<RadioResult> SelectAsync(Guid userId, RadioCommand command, CancellationToken cancellationToken = default);

    /// <summary>
    /// The genres, moods and artists offered to the user as radios, those the user listens to most first, then those
    /// with the most songs; at most <see cref="Selections.RadioStationLimits.MaxPerKind"/> of each.
    /// </summary>
    Task<RadioStationsRow> ListStationsAsync(Guid userId, CancellationToken cancellationToken = default);
}
