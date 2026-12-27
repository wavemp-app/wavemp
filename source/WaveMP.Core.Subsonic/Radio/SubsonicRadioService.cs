using WaveMP.Core.Radio.Selections;
using WaveMP.Core.Radio.Services;
using WaveMP.Core.Radio.Stations;
using WaveMP.Core.Subsonic.Authentication;
using WaveMP.Core.Subsonic.Browsing;
using WaveMP.Core.Subsonic.Elements;
using WaveMP.Core.Subsonic.Requests;
using WaveMP.Core.Subsonic.Responses;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Subsonic.Radio;

internal sealed class SubsonicRadioService(
    IRadioService radio,
    IRadioRepository repository,
    SubsonicElementLoader loader) : ISubsonicRadioService
{
    /// <summary>
    /// Default number of songs, as in the specification.
    /// </summary>
    public const int DefaultCount = 50;

    /// <summary>
    /// Most songs of one request: as many as one request of the radio of WaveMP.
    /// </summary>
    public const int MaxCount = RadioLimits.MaxCount;

    public async Task<SubsonicResponse> GetSimilarSongsAsync(
        SubsonicUser user,
        SubsonicParameters parameters,
        bool byArtistOnly,
        CancellationToken cancellationToken = default)
    {
        if (parameters.Get("id") is not { } rawId)
        {
            return SubsonicResponse.Failed(SubsonicErrorCode.MissingParameter);
        }

        RadioStation? station = SubsonicIds.Parse(rawId) is { } id
            ? await StationOfAsync(id, byArtistOnly, cancellationToken)
            : null;
        if (station is null)
        {
            return SubsonicResponse.Failed(SubsonicErrorCode.NotFound);
        }

        string name = byArtistOnly ? "similarSongs2" : "similarSongs";
        int count = SubsonicLimits.Size(parameters.GetInt("count"), DefaultCount, MaxCount);
        if (count == 0)
        {
            return SubsonicResponse.Ok(new SubsonicElement(name));
        }

        RadioResult result = await radio.SelectAsync(
            user.Id,
            new RadioCommand(station, [], [], [], count),
            cancellationToken);
        if (result.Status != RadioStatus.Ok)
        {
            return SubsonicResponse.Failed(SubsonicErrorCode.NotFound);
        }

        IReadOnlyList<SubsonicElement> songs = await loader.SongsByIdsAsync(
            user.Id,
            [.. result.Tracks.Select(item => item.Track.Id)],
            cancellationToken: cancellationToken);
        return SubsonicResponse.Ok(new SubsonicElement(name).AddList("song", songs));
    }

    /// <summary>
    /// The radio of the song, album or artist with the id; only of the artist for <c>getSimilarSongs2</c>.
    /// </summary>
    private async Task<RadioStation?> StationOfAsync(Guid id, bool byArtistOnly, CancellationToken cancellationToken)
    {
        if (!byArtistOnly)
        {
            if (await repository.ExistsAsync(RadioSeedType.Track, id, cancellationToken))
            {
                return new RadioStation(RadioStationKind.Track, id);
            }

            if (await repository.ExistsAsync(RadioSeedType.Album, id, cancellationToken))
            {
                return new RadioStation(RadioStationKind.Album, id);
            }
        }

        return await repository.ExistsAsync(RadioSeedType.Artist, id, cancellationToken)
            ? new RadioStation(RadioStationKind.Artist, id)
            : null;
    }
}
