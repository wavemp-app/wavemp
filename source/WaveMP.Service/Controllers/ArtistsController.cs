using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Library.Albums;
using WaveMP.Core.Library.Artists;
using WaveMP.Core.Library.Groups;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.Queries;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The artists of the library and their albums.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1/artists")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class ArtistsController(IArtistService artists, IListGroupService groups) : ControllerBase
{
    /// <summary>
    /// Lists the artists, sorted and optionally searched. Sorted by Name, every artist carries its group (see
    /// ListArtistGroups); the artists of a group are always consecutive.
    /// </summary>
    /// <param name="offset">Number of artists to skip.</param>
    /// <param name="limit">Maximum number of artists of the page.</param>
    /// <param name="sort">Sort key; Name by default, Relevance with q. Relevance without q falls back to the default.
    /// </param>
    /// <param name="direction">Sort direction; descending by default for FirstSeenAt and Relevance, otherwise
    /// ascending.</param>
    /// <param name="q">Search text: only artists whose name or one of whose aliases contains it or is similar to it,
    /// tolerant like SearchLibrary.</param>
    /// <param name="myMusic">Only artists of the "my music" of the current profile, as track or album artist.</param>
    /// <param name="sourceId">Only artists with tracks of this media source, as track or album artist.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of artists.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet(Name = "ListArtists")]
    [ProducesResponseType<PageDto<ArtistDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<ArtistDto>>> ListArtistsAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        [FromQuery] ArtistSortDto? sort = null,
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

        ArtistListRequest request = new(
            offset,
            limit,
            sort?.ToEntity(),
            direction?.ToEntity(),
            q,
            User.GetUserId(),
            myMusic,
            sourceId);
        Page<ArtistRow> page = await artists.ListAsync(request, cancellationToken);
        IReadOnlyDictionary<Guid, ListItemGroup> itemGroups = await groups.GroupArtistsAsync(
            request,
            [.. page.Items.Select(artist => artist.Id)],
            cancellationToken);
        return Ok(page.ToDto(artist => artist.ToDto(itemGroups.GroupOf(artist.Id))));
    }

    /// <summary>
    /// Lists the groups of the artist list (ListArtists) with the same sort order, search and filters: sorted by Name,
    /// the artists of one letter of the name (kind Letter, "#" last). FirstSeenAt and Relevance have no groups (an
    /// empty page). Every group appears once, in both directions. The position of a group is the offset of
    /// ListArtists at which it starts. Offset and limit page the groups.
    /// </summary>
    /// <param name="offset">Number of groups to skip.</param>
    /// <param name="limit">Maximum number of groups of the page.</param>
    /// <param name="sort">Sort key of the artist list; Name by default, Relevance with q.</param>
    /// <param name="direction">Sort direction of the artist list, defaults as in ListArtists.</param>
    /// <param name="q">Search text of the artist list.</param>
    /// <param name="myMusic">Only artists of the "my music" of the current profile, as track or album artist.</param>
    /// <param name="sourceId">Only artists with tracks of this media source, as track or album artist.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of groups.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet("groups", Name = "ListArtistGroups")]
    [ProducesResponseType<PageDto<ListGroupDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<ListGroupDto>>> ListArtistGroupsAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.GroupMaxLimit)] int limit = PageLimits.GroupMaxLimit,
        [FromQuery] ArtistSortDto? sort = null,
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

        Page<ListGroup> page = await groups.ListArtistGroupsAsync(
            new ArtistListRequest(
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

    /// <summary>
    /// Returns an artist.
    /// </summary>
    /// <param name="id">Id of the artist.</param>
    /// <param name="myMusic">The numbers of albums and tracks count only the albums with tracks of the "my music" of
    /// the current profile and only the tracks of the "my music" (as on the artist page in "my music"), so never a
    /// track with a thumbs down.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The artist.</response>
    /// <response code="404">The artist does not exist (code <c>artist.not_found</c>).</response>
    [HttpGet("{id:guid}", Name = "GetArtist")]
    [ProducesResponseType<ArtistDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<ArtistDto>> GetArtistAsync(
        Guid id,
        [FromQuery] bool myMusic = false,
        CancellationToken cancellationToken = default)
    {
        ArtistRow? artist = await artists.GetAsync(id, User.GetUserId(), myMusic, cancellationToken);
        return artist is null
            ? this.Problem(ProblemCodeDto.ArtistNotFound, StatusCodes.Status404NotFound)
            : Ok(artist.ToDto());
    }

    /// <summary>
    /// Lists the albums of an artist: albums with the artist as album artist and albums with tracks of the artist.
    /// </summary>
    /// <param name="id">Id of the artist.</param>
    /// <param name="offset">Number of albums to skip.</param>
    /// <param name="limit">Maximum number of albums of the page.</param>
    /// <param name="sort">Sort key; Artist by default, Relevance with q. Relevance without q falls back to the default.
    /// </param>
    /// <param name="direction">Sort direction; descending by default for FirstSeenAt and Relevance, otherwise
    /// ascending.</param>
    /// <param name="q">Search text: only albums whose title or album artist contains it or is similar to it.</param>
    /// <param name="genre">Only albums with tracks of this genre, without regard to case.</param>
    /// <param name="year">Only albums of this year.</param>
    /// <param name="myMusic">Only albums with tracks of the "my music" of the current profile; their genre, number of
    /// tracks and duration count only these tracks.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of albums.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    /// <response code="404">The artist does not exist (code <c>artist.not_found</c>).</response>
    [HttpGet("{id:guid}/albums", Name = "ListArtistAlbums")]
    [ProducesResponseType<PageDto<AlbumDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<PageDto<AlbumDto>>> ListArtistAlbumsAsync(
        Guid id,
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        [FromQuery] AlbumSortDto? sort = null,
        [FromQuery] SortDirectionDto? direction = null,
        [FromQuery, StringLength(LibraryLimits.TextMaxLength)] string? q = null,
        [FromQuery, StringLength(LibraryLimits.GenreMaxLength)] string? genre = null,
        [FromQuery, Range(LibraryLimits.MinYear, LibraryLimits.MaxYear)] int? year = null,
        [FromQuery] bool myMusic = false,
        CancellationToken cancellationToken = default)
    {
        this.ValidateEnum(sort, nameof(sort));
        this.ValidateEnum(direction, nameof(direction));
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        Page<AlbumRow>? page = await artists.ListAlbumsAsync(
            id,
            new AlbumListRequest(
                offset,
                limit,
                sort?.ToEntity(),
                direction?.ToEntity(),
                q,
                Genre: genre,
                Year: year,
                UserId: User.GetUserId(),
                MyMusic: myMusic),
            cancellationToken);
        return page is null
            ? this.Problem(ProblemCodeDto.ArtistNotFound, StatusCodes.Status404NotFound)
            : Ok(page.ToDto(album => album.ToDto()));
    }
}
