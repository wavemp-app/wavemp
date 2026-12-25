using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Library.Tracks;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.Queries;

namespace WaveMP.Service.Controllers;

/// <summary>
/// Random selections of songs for the current profile, by the rules every random selection follows.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1/me/random-tracks")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class RandomTracksController(ITrackService tracks) : ControllerBase
{
    /// <summary>
    /// Draws songs of the library at random for the current profile ("shuffle all songs"), in the order they were
    /// drawn, each song at most once: only songs with an audio file; never a song with the thumbs down of the profile;
    /// songs with 4 or 5 stars come more often (1.5 and 2 times), songs with 1 or 2 stars less often (a quarter and
    /// half as often), songs without rating or with 3 stars are neutral, and favorites come 1.5 times as often. Every
    /// call draws anew. The page always starts at offset 0; its total counts the songs the selection could choose.
    /// </summary>
    /// <param name="limit">Maximum number of songs.</param>
    /// <param name="myMusic">Only songs of the "my music" of the current profile.</param>
    /// <param name="sourceId">Only songs of this media source.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The drawn songs.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet(Name = "ListMyRandomTracks")]
    [ProducesResponseType<PageDto<TrackDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<TrackDto>>> ListMyRandomTracksAsync(
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        [FromQuery] bool myMusic = false,
        [FromQuery] Guid? sourceId = null,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        Page<TrackRow> page = await tracks.ListRandomAsync(
            new RandomTrackQuery(User.GetUserId(), limit, myMusic, sourceId),
            cancellationToken);
        return Ok(page.ToDto(track => track.ToDto()));
    }
}
