using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Radio.Selections;
using WaveMP.Core.Radio.Services;
using WaveMP.Core.Radio.Stations;
using WaveMP.Core.Streaming.Formats;
using WaveMP.Core.Streaming.Signatures;
using WaveMP.Core.Streaming.Sources;
using WaveMP.Core.Transcoding.Services;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.Signatures;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The radios of the current profile: endless music the server chooses while it plays, and the radios offered on the
/// home page.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1/me/radio")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class RadioController(
    IRadioService radio,
    IStreamService streams,
    ITranscodingService transcoding,
    MediaUrlFactory urls) : ControllerBase
{
    /// <summary>
    /// Chooses the next songs of a radio. A radio is no fixed list: clients ask for a few songs at a time while it
    /// plays, with the songs it played so far and those the user skipped, and it goes on as long as the library has
    /// songs. Everything is computed locally from the library and the listening of the profile. The personal radio
    /// prefers music like the music the profile listens to: its artists, genres, moods and decades, songs heard in the
    /// same sessions or kept in the same playlists, favorites and stars, recent plays more than old ones. Songs the
    /// profile played rarely or never and songs it often skips come less often; about a fifth of the songs are less
    /// played but similar songs, which keep it fresh. The radio of a genre or mood only plays songs of it, those the
    /// profile likes first. The radio of an artist, an album or a song plays songs like them: mostly of the same and of
    /// closely related artists (heard in the same sessions or kept in the same playlists), then of the same and close
    /// genres, moods and decades; the album itself does not play, and the song itself is not chosen either (clients
    /// play it first). It stays close to its seed: songs of far genres never come (also not through playlists,
    /// sessions or discoveries), songs of unknown genre (none, a placeholder genre such as Music, or one the server
    /// does not know) only once no closer song is left and at most one in ten; its share of less played songs is half
    /// that of the personal radio. Skips during the radio make songs of the same artists come less often, songs of the
    /// radio marked as favorite make similar songs come more often. Songs with the thumbs down never come, songs with
    /// 4 or 5 stars more often, songs with 1 or 2 stars less often, songs played within the last 24 hours less often,
    /// the songs of the radio so far only once every other song was played; songs that only have a music video only
    /// while the profile includes them in autoplay (setting autoplay.includeVideoOnly). Every song comes with its
    /// playback for the formats of the client, as GetTrackPlayback answers, including the signed stream URL, and the
    /// reason why the radio chose it.
    /// </summary>
    /// <param name="request">The radio, its songs so far and the formats of the client.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The next songs; empty only if the library has no matching song.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>), e.g. a radio other than Personal
    /// without <c>station.seedId</c> (<c>required</c>), more than 500 <c>playedTrackIds</c>, <c>skippedTrackIds</c> or
    /// <c>excludedTrackIds</c> (<c>max_items</c>), a <c>count</c> out of range (<c>out_of_range</c>) or missing, too
    /// many or unknown <c>audioFormats</c>.</response>
    /// <response code="404">The genre, mood, artist, album or song of the radio does not exist (code
    /// <c>radio.seed_not_found</c>) or the profile was deleted in the meantime (code <c>user.not_found</c>).
    /// </response>
    [ApiKeyPermission(ApiKeyPermission.ControlPlayback)]
    [HttpPost("next", Name = "SelectMyRadioTracks")]
    [Consumes("application/json")]
    [ProducesResponseType<RadioResultDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<RadioResultDto>> SelectMyRadioTracksAsync(
        RadioRequestDto request,
        CancellationToken cancellationToken)
    {
        RadioStation station = request.Station.ToStation();
        if (station.SeedType is not null && station.SeedId is null)
        {
            ModelState.AddValidationError("station.seedId", ValidationErrorCodeDto.Required);
            return ValidationProblem();
        }

        RadioResult result = await radio.SelectAsync(
            User.GetUserId(),
            new RadioCommand(
                station,
                request.PlayedTrackIds ?? [],
                request.SkippedTrackIds ?? [],
                request.ExcludedTrackIds ?? [],
                request.Count ?? RadioLimits.DefaultCount),
            cancellationToken);
        switch (result.Status)
        {
            case RadioStatus.UserNotFound:
                return this.Problem(ProblemCodeDto.UserNotFound, StatusCodes.Status404NotFound);
            case RadioStatus.SeedNotFound:
                return this.Problem(ProblemCodeDto.RadioSeedNotFound, StatusCodes.Status404NotFound);
        }

        HashSet<AudioFormat> formats = [.. request.AudioFormats.Select(format => format.ToEntity())];
        List<RadioTrackDto> items = [];
        foreach (RadioTrack item in result.Tracks)
        {
            TrackPlaybackDto? playback = await DecideAsync(item.Track.Id, formats, cancellationToken);
            if (playback is not null)
            {
                items.Add(new RadioTrackDto
                {
                    Track = item.Track.ToDto(),
                    Playback = playback,
                    Reason = item.Reason.ToDto(),
                });
            }
        }

        Response.Headers.CacheControl = "no-store";
        return Ok(new RadioResultDto { Items = items });
    }

    /// <summary>
    /// Lists the radios offered to the current profile besides its personal radio: genres, moods and artists, each
    /// those the profile listened to most (of its last 2000 plays) first, then those with the most songs of the
    /// library; at most 8 of each.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The radios.</response>
    [HttpGet("stations", Name = "ListMyRadioStations")]
    [ProducesResponseType<RadioStationsDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<RadioStationsDto>> ListMyRadioStationsAsync(CancellationToken cancellationToken)
    {
        RadioStationsRow stations = await radio.ListStationsAsync(User.GetUserId(), cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return Ok(stations.ToDto());
    }

    /// <summary>
    /// The playback of a song as GetTrackPlayback decides it; <c>null</c> if the client cannot play it.
    /// </summary>
    private async Task<TrackPlaybackDto?> DecideAsync(
        Guid trackId,
        IReadOnlySet<AudioFormat> formats,
        CancellationToken cancellationToken)
    {
        PlaybackResult result = await streams.DecideAsync(trackId, formats, cancellationToken);
        if (!result.IsFound)
        {
            return null;
        }

        MediaUrl? stream = urls.CreatePlaybackUrl(
            HttpContext,
            trackId,
            result.Decision.Method,
            result.Source.Duration,
            transcoding.IsAvailable,
            MediaUrlTarget.Local);
        return stream is null ? null : result.Source.ToDto(result.Decision, stream);
    }
}
