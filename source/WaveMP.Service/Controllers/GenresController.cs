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
/// The genres of the tracks of the library.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1/genres")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class GenresController(ITrackService tracks, IListGroupService groups) : ControllerBase
{
    /// <summary>
    /// Lists the genres of the tracks with the number of their tracks and albums. Genres that differ only in case are
    /// one genre; use its name as genre filter of the track and album lists. Sorted by Name, every genre carries its
    /// group (see ListGenreGroups); the genres of a group are always consecutive.
    /// </summary>
    /// <param name="offset">Number of genres to skip.</param>
    /// <param name="limit">Maximum number of genres of the page.</param>
    /// <param name="sort">Sort key; Name by default.</param>
    /// <param name="direction">Sort direction; descending by default for TrackCount, otherwise ascending.</param>
    /// <param name="q">Search text: only genres that contain it or are similar to it.</param>
    /// <param name="myMusic">Only genres of the "my music" of the current profile, counted over these tracks.</param>
    /// <param name="sourceId">Only genres of the tracks of this media source, counted over these tracks. Combines with
    /// <c>myMusic</c>.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of genres.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet(Name = "ListGenres")]
    [ProducesResponseType<PageDto<GenreDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<GenreDto>>> ListGenresAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        [FromQuery] GenreSortDto? sort = null,
        [FromQuery] SortDirectionDto? direction = null,
        [FromQuery, StringLength(LibraryLimits.TextMaxLength)] string? q = null,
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

        GenreListRequest request = new(
            offset,
            limit,
            sort?.ToEntity(),
            direction?.ToEntity(),
            q,
            User.GetUserId(),
            myMusic,
            sourceId);
        Page<GenreRow> page = await tracks.ListGenresAsync(request, cancellationToken);
        IReadOnlyDictionary<Guid, ListItemGroup> itemGroups = await groups.GroupGenresAsync(
            request,
            [.. page.Items.Select(genre => genre.Id)],
            cancellationToken);
        return Ok(page.ToDto(genre => genre.ToDto(itemGroups.GroupOf(genre.Id))));
    }

    /// <summary>
    /// Lists the groups of the genre list (ListGenres) with the same sort order, search and filters: sorted by Name,
    /// the genres of one letter of the name (kind Letter, "#" last). TrackCount has no groups (an empty page). Every
    /// group appears once, in both directions. The position of a group is the offset of ListGenres at which it starts.
    /// Offset and limit page the groups.
    /// </summary>
    /// <param name="offset">Number of groups to skip.</param>
    /// <param name="limit">Maximum number of groups of the page.</param>
    /// <param name="sort">Sort key of the genre list; Name by default.</param>
    /// <param name="direction">Sort direction of the genre list, defaults as in ListGenres.</param>
    /// <param name="q">Search text of the genre list.</param>
    /// <param name="myMusic">Only genres of the "my music" of the current profile.</param>
    /// <param name="sourceId">Only genres of the tracks of this media source.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of groups.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet("groups", Name = "ListGenreGroups")]
    [ProducesResponseType<PageDto<ListGroupDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<ListGroupDto>>> ListGenreGroupsAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.GroupMaxLimit)] int limit = PageLimits.GroupMaxLimit,
        [FromQuery] GenreSortDto? sort = null,
        [FromQuery] SortDirectionDto? direction = null,
        [FromQuery, StringLength(LibraryLimits.TextMaxLength)] string? q = null,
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

        Page<ListGroup> page = await groups.ListGenreGroupsAsync(
            new GenreListRequest(
                offset,
                limit,
                sort?.ToEntity(),
                direction?.ToEntity(),
                q,
                User.GetUserId(),
                myMusic,
                sourceId),
            cancellationToken);
        return Ok(page.ToDto(group => group.ToDto()));
    }
}
