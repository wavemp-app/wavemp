using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Caching.Covers;
using WaveMP.Core.Library.Albums;
using WaveMP.Core.Library.Covers;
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
/// The albums of the library, their tracks and covers.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1/albums")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class AlbumsController(
    IAlbumService albums,
    ICoverCacheService covers,
    IListGroupService groups) : ControllerBase
{
    /// <summary>
    /// Lists the albums, sorted and optionally searched and filtered. In the sort orders with groups (see
    /// ListAlbumGroups) every album carries its group; the albums of a group are always consecutive.
    /// </summary>
    /// <param name="offset">Number of albums to skip.</param>
    /// <param name="limit">Maximum number of albums of the page.</param>
    /// <param name="sort">Sort key; Artist by default, Relevance with q. Relevance without q falls back to the default.
    /// </param>
    /// <param name="direction">Sort direction; descending by default for FirstSeenAt and Relevance, otherwise
    /// ascending.</param>
    /// <param name="q">Search text: only albums whose title or album artist contains it or is similar to it, tolerant
    /// like SearchLibrary.</param>
    /// <param name="artistId">Only albums with this album artist or with tracks of this artist.</param>
    /// <param name="genre">Only albums with tracks of this genre, without regard to case.</param>
    /// <param name="year">Only albums of this year.</param>
    /// <param name="myMusic">Only albums with tracks of the "my music" of the current profile. Combines with all other
    /// filters.</param>
    /// <param name="sourceId">Only albums with tracks of this media source.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of albums.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet(Name = "ListAlbums")]
    [ProducesResponseType<PageDto<AlbumDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<AlbumDto>>> ListAlbumsAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        [FromQuery] AlbumSortDto? sort = null,
        [FromQuery] SortDirectionDto? direction = null,
        [FromQuery, StringLength(LibraryLimits.TextMaxLength)] string? q = null,
        [FromQuery] Guid? artistId = null,
        [FromQuery, StringLength(LibraryLimits.GenreMaxLength)] string? genre = null,
        [FromQuery, Range(LibraryLimits.MinYear, LibraryLimits.MaxYear)] int? year = null,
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

        AlbumListRequest request = new(
            offset,
            limit,
            sort?.ToEntity(),
            direction?.ToEntity(),
            q,
            artistId,
            genre,
            year,
            User.GetUserId(),
            myMusic,
            sourceId);
        Page<AlbumRow> page = await albums.ListAsync(request, cancellationToken);
        IReadOnlyDictionary<Guid, ListItemGroup> itemGroups = await groups.GroupAlbumsAsync(
            request,
            [.. page.Items.Select(album => album.Id)],
            cancellationToken);
        return Ok(page.ToDto(album => album.ToDto(itemGroups.GroupOf(album.Id))));
    }

    /// <summary>
    /// Lists the groups of the album list (ListAlbums) with the same sort order, search and filters: sorted by Artist,
    /// the albums of one album artist (kind Artist, albums without album artist as kind Unknown, last); sorted by
    /// Title, the albums of one letter of the title (kind Letter, "#" last); sorted by Year, the albums of one year
    /// (kind Year, albums without year as kind Unknown, last). FirstSeenAt and Relevance have no groups (an empty
    /// page). Every group appears once, in both directions. The position of a group is the offset of ListAlbums at
    /// which it starts. Offset and limit page the groups.
    /// </summary>
    /// <param name="offset">Number of groups to skip.</param>
    /// <param name="limit">Maximum number of groups of the page.</param>
    /// <param name="sort">Sort key of the album list; Artist by default, Relevance with q.</param>
    /// <param name="direction">Sort direction of the album list, defaults as in ListAlbums.</param>
    /// <param name="q">Search text of the album list.</param>
    /// <param name="artistId">Only albums with this album artist or with tracks of this artist.</param>
    /// <param name="genre">Only albums with tracks of this genre, without regard to case.</param>
    /// <param name="year">Only albums of this year.</param>
    /// <param name="myMusic">Only albums with tracks of the "my music" of the current profile.</param>
    /// <param name="sourceId">Only albums with tracks of this media source.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of groups.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet("groups", Name = "ListAlbumGroups")]
    [ProducesResponseType<PageDto<ListGroupDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<ListGroupDto>>> ListAlbumGroupsAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.GroupMaxLimit)] int limit = PageLimits.GroupMaxLimit,
        [FromQuery] AlbumSortDto? sort = null,
        [FromQuery] SortDirectionDto? direction = null,
        [FromQuery, StringLength(LibraryLimits.TextMaxLength)] string? q = null,
        [FromQuery] Guid? artistId = null,
        [FromQuery, StringLength(LibraryLimits.GenreMaxLength)] string? genre = null,
        [FromQuery, Range(LibraryLimits.MinYear, LibraryLimits.MaxYear)] int? year = null,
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

        Page<ListGroup> page = await groups.ListAlbumGroupsAsync(
            new AlbumListRequest(
                offset,
                limit,
                sort?.ToEntity(),
                direction?.ToEntity(),
                q,
                artistId,
                genre,
                year,
                User.GetUserId(),
                myMusic,
                sourceId),
            cancellationToken);
        return Ok(page.ToDto(group => group.ToDto()));
    }

    /// <summary>
    /// Returns an album.
    /// </summary>
    /// <param name="id">Id of the album.</param>
    /// <param name="myMusic">Genre, number of tracks and duration count only the tracks of the album that belong to
    /// the "my music" of the current profile (as on the album page in "my music"), so never a track with a thumbs
    /// down.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The album.</response>
    /// <response code="404">The album does not exist (code <c>album.not_found</c>).</response>
    [HttpGet("{id:guid}", Name = "GetAlbum")]
    [ProducesResponseType<AlbumDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<AlbumDto>> GetAlbumAsync(
        Guid id,
        [FromQuery] bool myMusic = false,
        CancellationToken cancellationToken = default)
    {
        AlbumRow? album = await albums.GetAsync(id, User.GetUserId(), myMusic, cancellationToken);
        return album is null
            ? this.Problem(ProblemCodeDto.AlbumNotFound, StatusCodes.Status404NotFound)
            : Ok(album.ToDto());
    }

    /// <summary>
    /// Lists the tracks of an album, by default in the order of disc and track number.
    /// </summary>
    /// <param name="id">Id of the album.</param>
    /// <param name="offset">Number of tracks to skip.</param>
    /// <param name="limit">Maximum number of tracks of the page.</param>
    /// <param name="sort">Sort key; Album (disc and track number) by default, Relevance with q. Relevance without q
    /// falls back to the default.</param>
    /// <param name="direction">Sort direction; descending by default for FirstSeenAt and Relevance, otherwise
    /// ascending.</param>
    /// <param name="q">Search text: only tracks whose title, artist or album contains it or is similar to it.</param>
    /// <param name="hasAudio">Only tracks with (true) or without (false) an audio file.</param>
    /// <param name="hasVideo">Only tracks with (true) or without (false) a video file.</param>
    /// <param name="myMusic">Only the tracks of the album that belong to the "my music" of the current profile, so
    /// never a track with a thumbs down.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of tracks.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    /// <response code="404">The album does not exist (code <c>album.not_found</c>).</response>
    [HttpGet("{id:guid}/tracks", Name = "ListAlbumTracks")]
    [ProducesResponseType<PageDto<TrackDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<PageDto<TrackDto>>> ListAlbumTracksAsync(
        Guid id,
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        [FromQuery] TrackSortDto? sort = null,
        [FromQuery] SortDirectionDto? direction = null,
        [FromQuery, StringLength(LibraryLimits.TextMaxLength)] string? q = null,
        [FromQuery] bool? hasAudio = null,
        [FromQuery] bool? hasVideo = null,
        [FromQuery] bool myMusic = false,
        CancellationToken cancellationToken = default)
    {
        this.ValidateEnum(sort, nameof(sort));
        this.ValidateEnum(direction, nameof(direction));
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        TrackListRequest request = new(
            offset,
            limit,
            sort?.ToEntity(),
            direction?.ToEntity(),
            q,
            HasAudio: hasAudio,
            HasVideo: hasVideo,
            UserId: User.GetUserId(),
            MyMusic: myMusic);
        Page<TrackRow>? page = await albums.ListTracksAsync(id, request, cancellationToken);
        return page is null
            ? this.Problem(ProblemCodeDto.AlbumNotFound, StatusCodes.Status404NotFound)
            : Ok(page.ToDto(track => track.ToDto()));
    }

    /// <summary>
    /// Returns the picture of an album: its picture file (<c>cover.jpg</c> in its folder, or <c>Title.album.jpg</c> in
    /// a folder shared with other albums) or its picture kept in the data folder; never a picture embedded in its
    /// songs, the cover of a song or another album or the picture of an artist. Without one it answers 404 and the
    /// clients show their placeholder. With size, the picture is scaled to fit into a square of 96, 192, 300, 600, 1000
    /// or 2000 pixels (the requested size rounded up, at most 2000; never enlarged) and delivered as WebP from the
    /// cache; without size, as stored (JPEG, PNG, WebP, GIF or BMP). Every picture carries a strong ETag of its version
    /// and size, Last-Modified and Cache-Control: private, no-cache; a request with a matching If-None-Match returns
    /// 304.
    /// </summary>
    /// <param name="id">Id of the album.</param>
    /// <param name="size">Largest width and height in pixels the client shows the picture with (1 to 4096), its width
    /// in CSS pixels times the pixel density of the screen; the server rounds it up to 96, 192, 300, 600, 1000 or
    /// 2000.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The picture.</response>
    /// <response code="400">Invalid size (code <c>request.invalid</c>).</response>
    /// <response code="404">The album does not exist (code <c>album.not_found</c>) or has no cover (code
    /// <c>cover.not_found</c>).</response>
    [HttpGet("{id:guid}/cover", Name = "GetAlbumCover")]
    [ProducesResponseType<Stream>(
        StatusCodes.Status200OK,
        ImageFormats.Jpeg,
        ImageFormats.Png,
        ImageFormats.WebP,
        ImageFormats.Gif,
        ImageFormats.Bmp)]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> GetAlbumCoverAsync(
        Guid id,
        [FromQuery, Range(CoverSizes.MinRequested, CoverSizes.MaxRequested)] int? size = null,
        CancellationToken cancellationToken = default)
    {
        CoverDeliveryResult result = await covers.GetAlbumCoverAsync(id, size, cancellationToken);
        return this.Cover(result, ProblemCodeDto.AlbumNotFound);
    }
}
