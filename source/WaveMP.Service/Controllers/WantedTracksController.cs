using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Playlists.WantedTracks;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.Queries;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The wanted songs, for admins only: songs that playlists of the profiles want although the library has no file of
/// them (songs of imported playlists the library did not have). A scan that finds the file of a wanted song attaches
/// it, and the song keeps its id; a song of the library that is only similar is offered as a possible match. A wanted
/// song no playlist wants any more is removed.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[Route("api/v1/wanted-tracks")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class WantedTracksController(IWantedTrackService wantedTracks) : ControllerBase
{
    /// <summary>
    /// Lists the wanted songs of a state (still wanted by default) with the playlists that want them and their
    /// possible matches, sorted and optionally searched.
    /// </summary>
    /// <param name="offset">Number of songs to skip.</param>
    /// <param name="limit">Maximum number of songs of the page.</param>
    /// <param name="state">Which songs; Wanted by default.</param>
    /// <param name="sort">Sort key; CreatedAt by default.</param>
    /// <param name="direction">Sort direction; descending (the newest first) by default for CreatedAt and Wishes,
    /// otherwise ascending.</param>
    /// <param name="q">Only songs whose title, artist or album contains the text, without regard to case.</param>
    /// <param name="trackId">Only songs with a possible match of this track of the library, e.g. for a song of the
    /// review inbox.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of wanted songs.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet(Name = "ListWantedTracks")]
    [ProducesResponseType<PageDto<WantedTrackDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<WantedTrackDto>>> ListWantedTracksAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        [FromQuery] WantedTrackStateDto state = WantedTrackStateDto.Wanted,
        [FromQuery] WantedTrackSortDto sort = WantedTrackSortDto.CreatedAt,
        [FromQuery] SortDirectionDto? direction = null,
        [FromQuery, StringLength(LibraryLimits.TextMaxLength)] string? q = null,
        [FromQuery] Guid? trackId = null,
        CancellationToken cancellationToken = default)
    {
        this.ValidateEnum<WantedTrackStateDto>(state, nameof(state));
        this.ValidateEnum<WantedTrackSortDto>(sort, nameof(sort));
        this.ValidateEnum(direction, nameof(direction));
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        SortDirectionDto order = direction
            ?? (sort is WantedTrackSortDto.CreatedAt or WantedTrackSortDto.Wishes
                ? SortDirectionDto.Desc
                : SortDirectionDto.Asc);
        Page<WantedTrackItem> page = await wantedTracks.ListAsync(
            new WantedTrackListQuery(
                state.ToEntity(),
                offset,
                limit,
                sort.ToEntity(),
                order.ToEntity(),
                string.IsNullOrWhiteSpace(q) ? null : q.Trim(),
                trackId),
            cancellationToken);
        return Ok(page.ToDto(item => item.ToDto()));
    }

    /// <summary>
    /// Returns a wanted song.
    /// </summary>
    /// <param name="id">Id of the wanted song.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The wanted song.</response>
    /// <response code="404">The wanted song does not exist (any more) (code <c>wanted.not_found</c>).</response>
    [HttpGet("{id:guid}", Name = "GetWantedTrack")]
    [ProducesResponseType<WantedTrackDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<WantedTrackDto>> GetWantedTrackAsync(Guid id, CancellationToken cancellationToken)
    {
        WantedTrackItem? item = await wantedTracks.GetAsync(id, cancellationToken);
        return item is null
            ? this.Problem(ProblemCodeDto.WantedTrackNotFound, StatusCodes.Status404NotFound)
            : Ok(item.ToDto());
    }

    /// <summary>
    /// Marks a wanted song as "will not be added" or as wanted again. The song leaves the list of wanted songs but
    /// stays in its playlists, where clients show it greyed out with a mark; a file found later is still attached.
    /// </summary>
    /// <param name="id">Id of the wanted song.</param>
    /// <param name="request">The changes.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The wanted song.</response>
    /// <response code="404">The wanted song does not exist (any more) (code <c>wanted.not_found</c>).</response>
    [HttpPatch("{id:guid}", Name = "UpdateWantedTrack")]
    [Consumes("application/json")]
    [ProducesResponseType<WantedTrackDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<WantedTrackDto>> UpdateWantedTrackAsync(
        Guid id,
        UpdateWantedTrackDto request,
        CancellationToken cancellationToken)
    {
        WantedTrackItem? item = request.Declined is { } declined
            ? await wantedTracks.SetDeclinedAsync(id, declined, User.GetUserId(), cancellationToken)
            : await wantedTracks.GetAsync(id, cancellationToken);
        return item is null
            ? this.Problem(ProblemCodeDto.WantedTrackNotFound, StatusCodes.Status404NotFound)
            : Ok(item.ToDto());
    }

    /// <summary>
    /// Confirms that a song of the library is the wanted song, e.g. a possible match: every entry of the wanted song
    /// in the playlists of all profiles refers to the song from now on and keeps its position. The wanted song is
    /// removed.
    /// </summary>
    /// <param name="id">Id of the wanted song.</param>
    /// <param name="request">The song of the library.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The playlists refer to the song of the library.</response>
    /// <response code="404">The wanted song does not exist (any more) (code <c>wanted.not_found</c>) or the
    /// track does not exist (code <c>track.not_found</c>).</response>
    [HttpPut("{id:guid}/track", Name = "AttachWantedTrack")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> AttachWantedTrackAsync(
        Guid id,
        AttachWantedTrackDto request,
        CancellationToken cancellationToken)
    {
        WantedTrackAttachStatus status = await wantedTracks.AttachAsync(id, request.TrackId, cancellationToken);
        return status switch
        {
            WantedTrackAttachStatus.Attached => NoContent(),
            WantedTrackAttachStatus.TrackNotFound => this.Problem(
                ProblemCodeDto.TrackNotFound,
                StatusCodes.Status404NotFound),
            _ => this.Problem(ProblemCodeDto.WantedTrackNotFound, StatusCodes.Status404NotFound),
        };
    }

    /// <summary>
    /// Dismisses a possible match of a wanted song: the song of the library is not the wanted song and is not offered
    /// again.
    /// </summary>
    /// <param name="id">Id of the wanted song.</param>
    /// <param name="trackId">Id of the track of the possible match.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The match is dismissed.</response>
    /// <response code="404">The wanted song or the match does not exist (code
    /// <c>wanted.match_not_found</c>).</response>
    [HttpDelete("{id:guid}/possible-matches/{trackId:guid}", Name = "DismissWantedTrackMatch")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> DismissWantedTrackMatchAsync(
        Guid id,
        Guid trackId,
        CancellationToken cancellationToken)
    {
        return await wantedTracks.DismissMatchAsync(id, trackId, cancellationToken)
            ? NoContent()
            : this.Problem(ProblemCodeDto.WantedTrackMatchNotFound, StatusCodes.Status404NotFound);
    }
}
