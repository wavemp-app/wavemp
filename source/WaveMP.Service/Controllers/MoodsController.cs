using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Library.Groups;
using WaveMP.Core.Library.Tracks;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Service.ApiKeys;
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
[ApiKeyByMethod]
[Route("api/v1/moods")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class MoodsController(ITrackService tracks, IListGroupService groups) : ControllerBase
{
    /// <summary>
    /// Lists the moods of the tracks with the number of their tracks and albums. Moods whose names differ only in case,
    /// diacritics, spaces or punctuation are one mood; use its name as mood filter of the track list. An empty page
    /// means the library has no moods. Sorted by Name, every mood carries its group (see ListMoodGroups); the moods of
    /// a group are always consecutive.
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

        MoodListRequest request = new(
            offset,
            limit,
            sort?.ToEntity(),
            direction?.ToEntity(),
            User.GetUserId(),
            myMusic,
            sourceId);
        Page<MoodRow> page = await tracks.ListMoodsAsync(request, cancellationToken);
        IReadOnlyDictionary<Guid, ListItemGroup> itemGroups = await groups.GroupMoodsAsync(
            request,
            [.. page.Items.Select(mood => mood.Id)],
            cancellationToken);
        return Ok(page.ToDto(mood => mood.ToDto(itemGroups.GroupOf(mood.Id))));
    }

    /// <summary>
    /// Lists the groups of the mood list (ListMoods) with the same sort order and filters: sorted by Name, the moods of
    /// one letter of the name (kind Letter, "#" last). TrackCount has no groups (an empty page). Every group appears
    /// once, in both directions. The position of a group is the offset of ListMoods at which it starts. Offset and
    /// limit page the groups.
    /// </summary>
    /// <param name="offset">Number of groups to skip.</param>
    /// <param name="limit">Maximum number of groups of the page.</param>
    /// <param name="sort">Sort key of the mood list; Name by default.</param>
    /// <param name="direction">Sort direction of the mood list, defaults as in ListMoods.</param>
    /// <param name="myMusic">Only moods of the "my music" of the current profile.</param>
    /// <param name="sourceId">Only moods of the tracks of this media source.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of groups.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet("groups", Name = "ListMoodGroups")]
    [ProducesResponseType<PageDto<ListGroupDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<ListGroupDto>>> ListMoodGroupsAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.GroupMaxLimit)] int limit = PageLimits.GroupMaxLimit,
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

        Page<ListGroup> page = await groups.ListMoodGroupsAsync(
            new MoodListRequest(
                offset,
                limit,
                sort?.ToEntity(),
                direction?.ToEntity(),
                User.GetUserId(),
                myMusic,
                sourceId),
            cancellationToken);
        return Ok(page.ToDto(group => group.ToDto()));
    }
}
