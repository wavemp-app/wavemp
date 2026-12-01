using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Library.Tracks;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.Queries;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The moods of the tracks of the library, read from the mood tag of their files.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v1/moods")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class MoodsController(ITrackService tracks) : ControllerBase
{
    /// <summary>
    /// Lists the moods of the tracks with the number of their tracks and albums. Moods whose names differ only in case,
    /// diacritics, spaces or punctuation are one mood; use its name as mood filter of the track list. An empty page
    /// means the library has no moods.
    /// </summary>
    /// <param name="offset">Number of moods to skip.</param>
    /// <param name="limit">Maximum number of moods of the page.</param>
    /// <param name="sort">Sort key; Name by default.</param>
    /// <param name="direction">Sort direction; descending by default for TrackCount, otherwise ascending.</param>
    /// <param name="myMusic">Only moods of the "my music" of the current profile, counted over these tracks.</param>
    /// <param name="sourceId">Only moods of the tracks of this media source, counted over these tracks. Combines with
    /// <c>myMusic</c>.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of moods.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet(Name = "ListMoods")]
    [ProducesResponseType<PageDto<MoodDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<MoodDto>>> ListMoodsAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        [FromQuery] MoodSortDto? sort = null,
        [FromQuery] SortDirectionDto? direction = null,
        [FromQuery] bool myMusic = false,
        [FromQuery] Guid? sourceId = null,
        CancellationToken cancellationToken = default)
    {
        this.ValidateEnum(sort, nameof(sort));
        this.ValidateEnum(direction, nameof(direction));
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        Page<MoodRow> page = await tracks.ListMoodsAsync(
            new MoodListRequest(
                offset,
                limit,
                sort?.ToEntity(),
                direction?.ToEntity(),
                User.GetUserId(),
                myMusic,
                sourceId),
            cancellationToken);
        return Ok(page.ToDto(mood => mood.ToDto()));
    }
}
