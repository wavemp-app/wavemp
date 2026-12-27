using WaveMP.Core.Radio.Selections;
using WaveMP.Core.Users.Settings;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Radio.Services;

internal sealed class RadioService(
    IUserSettingsService settings,
    IRadioSelector selector,
    IRadioRepository radio,
    ITrackRepository tracks) : IRadioService
{
    public async Task<RadioResult> SelectAsync(
        Guid userId,
        RadioCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(command.Count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(command.Count, RadioLimits.MaxCount);

        UserSettings? userSettings = await settings.GetAsync(userId, cancellationToken);
        if (userSettings is null)
        {
            return RadioResult.Failed(RadioStatus.UserNotFound);
        }

        if (command.Station.SeedType is { } seedType
            && (command.Station.SeedId is not { } seedId
                || !await radio.ExistsAsync(seedType, seedId, cancellationToken)))
        {
            return RadioResult.Failed(RadioStatus.SeedNotFound);
        }

        IReadOnlyList<Guid> played = command.PlayedTrackIds.Count > RadioLimits.MaxPlayedTracks
            ? [.. command.PlayedTrackIds.TakeLast(RadioLimits.MaxPlayedTracks)]
            : command.PlayedTrackIds;

        // Songs that only have a music video follow the choice of the profile for autoplay.
        IReadOnlyList<RadioPick> chosen = await selector.SelectAsync(
            new RadioRequest(
                userId,
                command.Station,
                played,
                command.SkippedTrackIds,
                command.ExcludedTrackIds,
                command.Count,
                userSettings.AutoplayIncludeVideoOnly),
            cancellationToken);
        if (chosen.Count == 0)
        {
            return new RadioResult(RadioStatus.Ok, []);
        }

        // In the order of the choice; tracks removed in the meantime are left out.
        var rows = (await tracks.ListByIdsAsync([.. chosen.Select(pick => pick.TrackId)], userId, cancellationToken))
            .ToDictionary(row => row.Id);
        return new RadioResult(
            RadioStatus.Ok,
            [.. chosen
                .Where(pick => rows.ContainsKey(pick.TrackId))
                .Select(pick => new RadioTrack(rows[pick.TrackId], pick.Reason))]);
    }

    public Task<RadioStationsRow> ListStationsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return radio.ListStationsAsync(
            userId,
            RadioStationLimits.RecentPlays,
            RadioStationLimits.MaxPerKind,
            cancellationToken);
    }
}
