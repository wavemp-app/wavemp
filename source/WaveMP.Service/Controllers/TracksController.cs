using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Caching.Covers;
using WaveMP.Core.Collection.Ratings;
using WaveMP.Core.Library.Covers;
using WaveMP.Core.Library.Groups;
using WaveMP.Core.Library.Tracks;
using WaveMP.Core.Scanning.Edits;
using WaveMP.Core.Streaming.Signatures;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Filters;
using WaveMP.Service.Mappings;
using WaveMP.Service.Queries;
using WaveMP.Service.Signatures;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The tracks of the library, their covers and, for admins, their files and the metadata editor.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1/tracks")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class TracksController(
    ITrackService tracks,
    ICoverCacheService covers,
    ITrackMetadataEditor editor,
    IRatingService ratings,
    IListGroupService groups) : ControllerBase
{
    /// <summary>
    /// Lists the tracks, sorted and optionally searched and filtered. In the sort orders with groups (see
    /// ListTrackGroups) every track carries its group; the tracks of a group are always consecutive.
    /// </summary>
    /// <param name="offset">Number of tracks to skip.</param>
    /// <param name="limit">Maximum number of tracks of the page.</param>
    /// <param name="sort">Sort key; AlbumArtist by default, Relevance with q. Relevance without q falls back to the
    /// default.</param>
    /// <param name="direction">Sort direction of the key; descending by default for FirstSeenAt, Relevance and Rating,
    /// otherwise ascending. Disc and track number always ascend.</param>
    /// <param name="q">Search text: only tracks whose title, artist or album contains it or is similar to it,
    /// tolerant like SearchLibrary.</param>
    /// <param name="artistId">Only tracks of this artist or on albums of this album artist.</param>
    /// <param name="albumId">Only tracks of this album.</param>
    /// <param name="genre">Only tracks of this genre, without regard to case.</param>
    /// <param name="mood">Only tracks of this mood (see ListMoods), without regard to case, diacritics, spaces and
    /// punctuation.</param>
    /// <param name="year">Only tracks of this year.</param>
    /// <param name="hasAudio">Only tracks with (true) or without (false) an audio file.</param>
    /// <param name="hasVideo">Only tracks with (true) or without (false) a video file.</param>
    /// <param name="myMusic">Only tracks of the "my music" of the current profile: rated, marked as favorite (also
    /// through their album or artist) or in one of its playlists, but never a track with its thumbs down. Combines
    /// with all other filters.</param>
    /// <param name="sourceId">Only tracks of this media source.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of tracks.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet(Name = "ListTracks")]
    [ProducesResponseType<PageDto<TrackDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<TrackDto>>> ListTracksAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        [FromQuery] TrackSortDto? sort = null,
        [FromQuery] SortDirectionDto? direction = null,
        [FromQuery, StringLength(LibraryLimits.TextMaxLength)] string? q = null,
        [FromQuery] Guid? artistId = null,
        [FromQuery] Guid? albumId = null,
        [FromQuery, StringLength(LibraryLimits.GenreMaxLength)] string? genre = null,
        [FromQuery, StringLength(LibraryLimits.MoodMaxLength)] string? mood = null,
        [FromQuery, Range(LibraryLimits.MinYear, LibraryLimits.MaxYear)] int? year = null,
        [FromQuery] bool? hasAudio = null,
        [FromQuery] bool? hasVideo = null,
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

        TrackListRequest request = new(
            offset,
            limit,
            sort?.ToEntity(),
            direction?.ToEntity(),
            q,
            artistId,
            albumId,
            genre,
            year,
            hasAudio,
            hasVideo,
            User.GetUserId(),
            myMusic,
            sourceId,
            mood);
        Page<TrackRow> page = await tracks.ListAsync(request, cancellationToken);
        IReadOnlyDictionary<Guid, ListItemGroup> itemGroups = await groups.GroupTracksAsync(
            request,
            [.. page.Items.Select(track => track.Id)],
            cancellationToken);
        return Ok(page.ToDto(track => track.ToDto(itemGroups.GroupOf(track.Id))));
    }

    /// <summary>
    /// Lists the groups of the track list (ListTracks) with the same sort order, search and filters. Sorted by
    /// AlbumArtist or Album: the tracks of one album (kind Album), tracks without album by their artist (kind
    /// Artist), tracks without both as kind Unknown. Sorted by Artist: the tracks of one artist (kind Artist); by
    /// Genre: of one genre (kind Genre); by Year: of one year (kind Year); by Title: of one letter of the title (kind
    /// Letter). Tracks without artist, genre or year form a group of kind Unknown, and the letter "#" comes last.
    /// Duration, FirstSeenAt, Rating and Relevance have no groups (an empty page). Every group appears once, in both
    /// directions. The position of a group is the offset of ListTracks at which it starts, so a client can jump to a
    /// group without loading the tracks before it. Offset and limit page the groups.
    /// </summary>
    /// <param name="offset">Number of groups to skip.</param>
    /// <param name="limit">Maximum number of groups of the page.</param>
    /// <param name="sort">Sort key of the track list; AlbumArtist by default, Relevance with q.</param>
    /// <param name="direction">Sort direction of the track list, defaults as in ListTracks.</param>
    /// <param name="q">Search text of the track list.</param>
    /// <param name="artistId">Only tracks of this artist or on albums of this album artist.</param>
    /// <param name="albumId">Only tracks of this album.</param>
    /// <param name="genre">Only tracks of this genre, without regard to case.</param>
    /// <param name="mood">Only tracks of this mood (see ListMoods), without regard to case, diacritics, spaces and
    /// punctuation.</param>
    /// <param name="year">Only tracks of this year.</param>
    /// <param name="hasAudio">Only tracks with (true) or without (false) an audio file.</param>
    /// <param name="hasVideo">Only tracks with (true) or without (false) a video file.</param>
    /// <param name="myMusic">Only tracks of the "my music" of the current profile.</param>
    /// <param name="sourceId">Only tracks of this media source.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of groups.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet("groups", Name = "ListTrackGroups")]
    [ProducesResponseType<PageDto<ListGroupDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<ListGroupDto>>> ListTrackGroupsAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.GroupMaxLimit)] int limit = PageLimits.GroupMaxLimit,
        [FromQuery] TrackSortDto? sort = null,
        [FromQuery] SortDirectionDto? direction = null,
        [FromQuery, StringLength(LibraryLimits.TextMaxLength)] string? q = null,
        [FromQuery] Guid? artistId = null,
        [FromQuery] Guid? albumId = null,
        [FromQuery, StringLength(LibraryLimits.GenreMaxLength)] string? genre = null,
        [FromQuery, StringLength(LibraryLimits.MoodMaxLength)] string? mood = null,
        [FromQuery, Range(LibraryLimits.MinYear, LibraryLimits.MaxYear)] int? year = null,
        [FromQuery] bool? hasAudio = null,
        [FromQuery] bool? hasVideo = null,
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

        TrackListRequest request = new(
            offset,
            limit,
            sort?.ToEntity(),
            direction?.ToEntity(),
            q,
            artistId,
            albumId,
            genre,
            year,
            hasAudio,
            hasVideo,
            User.GetUserId(),
            myMusic,
            sourceId,
            mood);
        Page<ListGroup> page = await groups.ListTrackGroupsAsync(request, cancellationToken);
        return Ok(page.ToDto(group => group.ToDto()));
    }

    /// <summary>
    /// Returns a track.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The track.</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>).</response>
    [HttpGet("{id:guid}", Name = "GetTrack")]
    [ProducesResponseType<TrackDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<TrackDto>> GetTrackAsync(Guid id, CancellationToken cancellationToken)
    {
        TrackRow? track = await tracks.GetAsync(id, User.GetUserId(), cancellationToken);
        return track is null
            ? this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound)
            : Ok(track.ToDto());
    }

    /// <summary>
    /// Rates a track for the current profile with 1 to 5 stars; 0 removes the rating. Every profile has its own
    /// ratings.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="request">The rating.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The rating is set.</response>
    /// <response code="400">The rating is missing or not between 0 and 5 (code <c>request.invalid</c>, field
    /// <c>rating</c> with <c>required</c> or <c>out_of_range</c> with min and max).</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>) or the profile was deleted in the
    /// meantime (code <c>user.not_found</c>).</response>
    [HttpPut("{id:guid}/rating", Name = "SetMyTrackRating")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> SetMyTrackRatingAsync(
        Guid id,
        UpdateTrackRatingDto request,
        CancellationToken cancellationToken)
    {
        RatingStatus status = await ratings.SetAsync(User.GetUserId(), id, request.Rating!.Value, cancellationToken);
        return status switch
        {
            RatingStatus.Done => NoContent(),
            RatingStatus.Invalid => InvalidRating(),
            _ => this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound),
        };
    }

    /// <summary>
    /// Returns the cover of a track as picture: the picture of its album (GetAlbumCover); if the album has none, its
    /// own cover (its picture file with the base name of the song, e.g. <c>Song.jpg</c>, otherwise the picture embedded
    /// in its file). A track never shows the picture of an artist, of another song or of another album; without any
    /// cover it has none and clients show their placeholder. With size, the picture is scaled to fit into a square of
    /// 96, 192, 300, 600, 1000 or 2000 pixels (the requested size rounded up, at most 2000; never enlarged) and
    /// delivered as WebP from the cache; without size, as stored (JPEG, PNG, WebP, GIF or BMP). Every picture carries a
    /// strong ETag of its version and size, Last-Modified and Cache-Control: private, no-cache; a request with a
    /// matching If-None-Match returns 304. Besides the session token, it accepts the signed cover URL of the playback
    /// endpoints for casting devices (query uid, sid, exp and sig), because they cannot send a token header.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="size">Largest width and height in pixels the client shows the picture with (1 to 4096), its width
    /// in CSS pixels times the pixel density of the screen; the server rounds it up to 96, 192, 300, 600, 1000 or
    /// 2000.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The picture.</response>
    /// <response code="400">Invalid size (code <c>request.invalid</c>).</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>) or has no cover (code
    /// <c>cover.not_found</c>).</response>
    [HttpGet("{id:guid}/cover", Name = MediaUrlFactory.TrackCoverRoute)]
    [Authorize(Policy = AuthorizationPolicies.Media)]
    [SignedMedia(MediaResource.TrackCover)]
    [ProducesResponseType<Stream>(
        StatusCodes.Status200OK,
        ImageFormats.Jpeg,
        ImageFormats.Png,
        ImageFormats.WebP,
        ImageFormats.Gif,
        ImageFormats.Bmp)]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> GetTrackCoverAsync(
        Guid id,
        [FromQuery, Range(CoverSizes.MinRequested, CoverSizes.MaxRequested)] int? size = null,
        CancellationToken cancellationToken = default)
    {
        CoverDeliveryResult result = await covers.GetTrackCoverAsync(id, size, cancellationToken);
        return this.Cover(result, ProblemCodeDto.TrackNotFound);
    }

    /// <summary>
    /// Lists the files of a track, for admins only: audio, video and its own pictures, also duplicates of lower
    /// quality, with their technical details.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="offset">Number of files to skip.</param>
    /// <param name="limit">Maximum number of files of the page.</param>
    /// <param name="sort">Sort key; Kind (audio, video, pictures, the primary file first) by default.</param>
    /// <param name="direction">Sort direction; ascending by default.</param>
    /// <param name="kind">Only files of this kind.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of files.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>).</response>
    [HttpGet("{id:guid}/files", Name = "ListTrackFiles")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType<PageDto<MediaFileDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<PageDto<MediaFileDto>>> ListTrackFilesAsync(
        Guid id,
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        [FromQuery] MediaFileSortDto? sort = null,
        [FromQuery] SortDirectionDto? direction = null,
        [FromQuery] MediaFileKindDto? kind = null,
        CancellationToken cancellationToken = default)
    {
        this.ValidateEnum(sort, nameof(sort));
        this.ValidateEnum(direction, nameof(direction));
        this.ValidateEnum(kind, nameof(kind));
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        Page<MediaFile>? page = await tracks.ListFilesAsync(
            id,
            new TrackFileListRequest(offset, limit, sort?.ToEntity(), direction?.ToEntity(), kind?.ToEntity()),
            cancellationToken);
        return page is null
            ? this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound)
            : Ok(page.ToDto(file => file.ToDto()));
    }

    /// <summary>
    /// Returns the metadata of a track as the metadata editor shows it, for admins only: the values of the tags of its
    /// audio file (values the tags do not contain come from the library, e.g. the folder and file name), whether the
    /// editor can write them and the audio file it writes. The file is checked each time.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The metadata of the track.</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>).</response>
    [HttpGet("{id:guid}/metadata", Name = "GetTrackMetadata")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType<TrackMetadataDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<TrackMetadataDto>> GetTrackMetadataAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        TrackMetadata? metadata = await editor.GetAsync(id, cancellationToken);
        return metadata is null
            ? this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound)
            : Ok(metadata.ToDto());
    }

    /// <summary>
    /// Writes metadata into the tags of the audio file of a track, for admins only, and reads the track again. Missing
    /// members stay unchanged; null or an empty text removes the value from the tags, and the library derives it from
    /// the folder and file name again. The previous tags are saved in the database first. Only the audio file that
    /// the track plays is written, never videos; file names stay as they are.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="request">The changed values.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The metadata of the track after reading it again.</response>
    /// <response code="400">Invalid values (code <c>request.invalid</c>).</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>).</response>
    /// <response code="409">The track has no audio file (code <c>track.no_audio</c>) or its audio file cannot be
    /// written (code <c>track.not_writable</c>).</response>
    [QueueAutoOrganize(AutoOrganizeTrigger.MetadataEdit)]
    [HttpPatch("{id:guid}/metadata", Name = "UpdateTrackMetadata")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [Consumes("application/json")]
    [ProducesResponseType<TrackMetadataDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<TrackMetadataDto>> UpdateTrackMetadataAsync(
        Guid id,
        UpdateTrackMetadataDto request,
        CancellationToken cancellationToken)
    {
        TrackMetadataResult result = await editor.UpdateAsync(id, request.ToChanges(), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(result.Metadata.ToDto());
        }

        return result.Error switch
        {
            TrackMetadataError.NoAudio => this.Problem(ProblemCodeDto.TrackNoAudio, StatusCodes.Status409Conflict),
            TrackMetadataError.NotWritable =>
                this.Problem(ProblemCodeDto.TrackNotWritable, StatusCodes.Status409Conflict),
            _ => this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound),
        };
    }

    /// <summary>
    /// The data annotations reject such ratings first; the service checks them again.
    /// </summary>
    private ActionResult InvalidRating()
    {
        ModelState.AddValidationError(
            "rating",
            ValidationErrorCodeDto.OutOfRange,
            TrackRatings.Min,
            TrackRatings.Max);
        return ValidationProblem();
    }
}
