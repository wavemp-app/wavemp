using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Images.Covers;
using WaveMP.Core.Library.Covers;
using WaveMP.Core.Metadata.Tags;
using WaveMP.Core.OnlineMetadata.Clients;
using WaveMP.Core.OnlineMetadata.Pictures;
using WaveMP.Core.OnlineMetadata.Searches;
using WaveMP.Core.OnlineMetadata.Updates;
using WaveMP.Data.Entities;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Filters;
using WaveMP.Service.Mappings;
using WaveMP.Service.OpenApiTransformers;
using WaveMP.Service.Queries;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The online search for album info, for admins only: matches of songs and albums in MusicBrainz, the covers of
/// their releases from the Cover Art Archive and applying the fields the admin confirms. Nothing is written before
/// that. While the search is switched off in its settings, every endpoint answers 409 (code
/// <c>lookup.disabled</c>) without sending a request to either service.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class OnlineMetadataController(
    IOnlineMetadataSearchService search,
    IOnlineMetadataApplier applier,
    IPictureSearchService pictures) : ControllerBase
{
    /// <summary>
    /// How long the browser may keep the preview of a cover; the covers of a release rarely change.
    /// </summary>
    private const string CoverCacheControl = "private, max-age=3600";

    /// <summary>
    /// The description of the Retry-After header of the 503 answers in the OpenAPI document.
    /// </summary>
    private const string LookupRetryAfter = "Only with code `lookup.rate_limited`: whole seconds (rounded up) "
        + "until WaveMP asks the service again. Missing if the wait is unknown.";

    /// <summary>
    /// Searches a song in MusicBrainz by its title, artist, album and duration (from its tags, otherwise from the
    /// folder and file name) and returns the matches with their degree of agreement, the best first, next to its
    /// current tags and what was searched by. The title, artist and album of the request replace those of the tags,
    /// e.g. for a song of the review inbox whose tags are wrong; the matches are rated against them. Requests to
    /// MusicBrainz wait in a queue that keeps the shortest time between two of them.
    /// </summary>
    /// <param name="id">Id of the song.</param>
    /// <param name="title">The title to search for; missing or empty for the title of the song.</param>
    /// <param name="artist">The artist to search for; missing for the artist of the song, empty to search without
    /// artist.</param>
    /// <param name="album">The album to search for; missing for the album of the song, empty to search without
    /// album.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The matches; empty if MusicBrainz knows none.</response>
    /// <response code="400">A search term is too long (code <c>request.invalid</c>).</response>
    /// <response code="404">The song does not exist (code <c>track.not_found</c>).</response>
    /// <response code="409">The online search is switched off (code <c>lookup.disabled</c>).</response>
    /// <response code="503">MusicBrainz cannot be reached or failed (code <c>lookup.unavailable</c>) or limits the
    /// requests for a while (code <c>lookup.rate_limited</c>, with Retry-After if the wait is known).</response>
    [HttpGet("api/v1/tracks/{id:guid}/online-matches", Name = "SearchTrackOnlineMatches")]
    [ProducesResponseType<OnlineTrackMatchesDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, LookupRetryAfter)]
    public async Task<ActionResult<OnlineTrackMatchesDto>> SearchTrackOnlineMatchesAsync(
        Guid id,
        [FromQuery, StringLength(LibraryLimits.NameMaxLength)] string? title,
        [FromQuery, StringLength(LibraryLimits.NameMaxLength)] string? artist,
        [FromQuery, StringLength(LibraryLimits.NameMaxLength)] string? album,
        CancellationToken cancellationToken)
    {
        // Model binding turns an empty value into null, but an empty artist or album means searching without it.
        TrackSearchTerms terms = new(
            title,
            artist ?? (Request.Query.ContainsKey("artist") ? string.Empty : null),
            album ?? (Request.Query.ContainsKey("album") ? string.Empty : null));
        TrackSearchResult result = await search.SearchTrackAsync(id, terms, cancellationToken);
        if (result is { Status: OnlineSearchStatus.Searched, Current: { } current, Lookup: { } lookup })
        {
            return Ok(new OnlineTrackMatchesDto
            {
                Current = current.ToDto(),
                Terms = lookup.ToDto(),
                Matches = [.. result.Matches.Select(match => match.ToDto())],
            });
        }

        return SearchProblem(result.Status, result.RetryAfter, ProblemCodeDto.TrackNotFound);
    }

    /// <summary>
    /// Searches an album in MusicBrainz by its title, album artist and number of songs and returns the releases that
    /// may be it with their degree of agreement, the best first, next to its current tags.
    /// </summary>
    /// <param name="id">Id of the album.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The matches; empty if MusicBrainz knows none.</response>
    /// <response code="404">The album does not exist (code <c>album.not_found</c>).</response>
    /// <response code="409">The online search is switched off (code <c>lookup.disabled</c>).</response>
    /// <response code="503">MusicBrainz cannot be reached or failed (code <c>lookup.unavailable</c>) or limits the
    /// requests for a while (code <c>lookup.rate_limited</c>, with Retry-After if the wait is known).</response>
    [HttpGet("api/v1/albums/{id:guid}/online-matches", Name = "SearchAlbumOnlineMatches")]
    [ProducesResponseType<OnlineAlbumMatchesDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, LookupRetryAfter)]
    public async Task<ActionResult<OnlineAlbumMatchesDto>> SearchAlbumOnlineMatchesAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        AlbumSearchResult result = await search.SearchAlbumAsync(id, cancellationToken);
        if (result.Status == OnlineSearchStatus.Searched && result.Current is { } current)
        {
            return Ok(new OnlineAlbumMatchesDto
            {
                Current = current.Values.ToDto(),
                TrackCount = current.TrackCount,
                EditableTrackCount = current.EditableTrackCount,
                Matches = [.. result.Matches.Select(match => match.ToDto())],
            });
        }

        return SearchProblem(result.Status, result.RetryAfter, ProblemCodeDto.AlbumNotFound);
    }

    /// <summary>
    /// Returns the front cover of a release from the Cover Art Archive as preview, before it is applied.
    /// </summary>
    /// <param name="releaseId">The MusicBrainz id of the release.</param>
    /// <param name="size">Size of the preview; small by default.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The picture.</response>
    /// <response code="400">Invalid size (code <c>request.invalid</c>).</response>
    /// <response code="404">The release has no cover (code <c>lookup.cover_not_found</c>).</response>
    /// <response code="409">The online search is switched off (code <c>lookup.disabled</c>).</response>
    /// <response code="503">The Cover Art Archive cannot be reached or failed (code
    /// <c>lookup.unavailable</c>) or limits the requests for a while (code <c>lookup.rate_limited</c>, with
    /// Retry-After if the wait is known).</response>
    [HttpGet("api/v1/online-releases/{releaseId:guid}/cover", Name = "GetOnlineReleaseCover")]
    [ProducesResponseType<Stream>(
        StatusCodes.Status200OK,
        ImageFormats.Jpeg,
        ImageFormats.Png,
        ImageFormats.WebP,
        ImageFormats.Gif,
        ImageFormats.Bmp)]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, LookupRetryAfter)]
    public async Task<IActionResult> GetOnlineReleaseCoverAsync(
        Guid releaseId,
        [FromQuery] OnlineCoverSizeDto size = OnlineCoverSizeDto.Small,
        CancellationToken cancellationToken = default)
    {
        CoverArtSize requested = size == OnlineCoverSizeDto.Large ? CoverArtSize.Large : CoverArtSize.Small;
        OnlineCoverPreview preview = await search.GetCoverAsync(releaseId, requested, cancellationToken);
        if (preview is { Status: OnlineStatus.Found, Picture: { } picture, ContentType: { } contentType })
        {
            Response.Headers.CacheControl = CoverCacheControl;
            return File(picture, contentType);
        }

        return preview.Status switch
        {
            OnlineStatus.NotFound => this.Problem(ProblemCodeDto.LookupCoverNotFound, StatusCodes.Status404NotFound),
            OnlineStatus.Disabled => this.Problem(ProblemCodeDto.LookupDisabled, StatusCodes.Status409Conflict),
            OnlineStatus.RateLimited => this.RateLimited(ProblemCodeDto.LookupRateLimited, preview.RetryAfter),
            _ => this.Problem(ProblemCodeDto.LookupUnavailable, StatusCodes.Status503ServiceUnavailable),
        };
    }

    /// <summary>
    /// Applies the fields of a match the admin confirmed to a song: the tags through the metadata editor (into the
    /// audio file only, its current tags saved as backup first) and the front cover of a release, stored as the
    /// picture of the song (<c>Song.jpg</c>): in the media folder if it can be written, otherwise in the data folder.
    /// The cover is downloaded first, so a failing Cover Art Archive changes nothing.
    /// </summary>
    /// <param name="id">Id of the song.</param>
    /// <param name="request">The tags and the release of the cover.</param>
    /// <param name="cancellationToken">Aborts the request before anything is written.</param>
    /// <response code="200">The metadata of the song read again and where the cover went.</response>
    /// <response code="400">Invalid values (code <c>request.invalid</c>).</response>
    /// <response code="404">The song does not exist (code <c>track.not_found</c>) or the release has no cover (code
    /// <c>lookup.cover_not_found</c>).</response>
    /// <response code="409">The online search is switched off (code <c>lookup.disabled</c>), the song has no audio
    /// file (code <c>track.no_audio</c>) or its audio file cannot be written (code
    /// <c>track.not_writable</c>).</response>
    /// <response code="503">The Cover Art Archive cannot be reached or failed (code
    /// <c>lookup.unavailable</c>) or limits the requests for a while (code <c>lookup.rate_limited</c>, with
    /// Retry-After if the wait is known).</response>
    [QueueAutoOrganize(AutoOrganizeTrigger.OnlineMetadata)]
    [HttpPost("api/v1/tracks/{id:guid}/online-metadata", Name = "ApplyTrackOnlineMetadata")]
    [Consumes("application/json")]
    [ProducesResponseType<OnlineTrackApplyResultDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, LookupRetryAfter)]
    public async Task<ActionResult<OnlineTrackApplyResultDto>> ApplyTrackOnlineMetadataAsync(
        Guid id,
        ApplyTrackOnlineMetadataDto request,
        CancellationToken cancellationToken)
    {
        TagChanges changes = request.Tags?.ToChanges() ?? new TagChanges();
        TrackApplyResult result =
            await applier.ApplyToTrackAsync(id, changes, request.CoverReleaseId, cancellationToken);
        if (result is { Error: null, Metadata: { } metadata })
        {
            return Ok(new OnlineTrackApplyResultDto { Metadata = metadata.ToDto(), Cover = result.Cover.ToDto() });
        }

        return ApplyProblem(result.Error, result.RetryAfter);
    }

    /// <summary>
    /// Applies the album fields of a match the admin confirmed (album, album artist, year, genre) to every song of an
    /// album whose audio file can be written, each through the metadata editor with a backup first, and the front
    /// cover of a release as cover of the album in the folder of the album, otherwise in the data folder.
    /// </summary>
    /// <param name="id">Id of the album.</param>
    /// <param name="request">The tags and the release of the cover.</param>
    /// <param name="cancellationToken">Aborts the request before anything is written.</param>
    /// <response code="200">How many songs were written and where the cover went.</response>
    /// <response code="400">Invalid values (code <c>request.invalid</c>).</response>
    /// <response code="404">The album does not exist (code <c>album.not_found</c>) or the release has no cover (code
    /// <c>lookup.cover_not_found</c>).</response>
    /// <response code="409">The online search is switched off (code <c>lookup.disabled</c>).</response>
    /// <response code="503">The Cover Art Archive cannot be reached or failed (code
    /// <c>lookup.unavailable</c>) or limits the requests for a while (code <c>lookup.rate_limited</c>, with
    /// Retry-After if the wait is known).</response>
    [QueueAutoOrganize(AutoOrganizeTrigger.OnlineMetadata, album: true)]
    [HttpPost("api/v1/albums/{id:guid}/online-metadata", Name = "ApplyAlbumOnlineMetadata")]
    [Consumes("application/json")]
    [ProducesResponseType<OnlineAlbumApplyResultDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, LookupRetryAfter)]
    public async Task<ActionResult<OnlineAlbumApplyResultDto>> ApplyAlbumOnlineMetadataAsync(
        Guid id,
        ApplyAlbumOnlineMetadataDto request,
        CancellationToken cancellationToken)
    {
        TagChanges changes = request.Tags?.ToChanges() ?? new TagChanges();
        AlbumApplyResult result =
            await applier.ApplyToAlbumAsync(id, changes, request.CoverReleaseId, cancellationToken);
        if (result is { Error: null, AlbumId: { } albumId })
        {
            return Ok(new OnlineAlbumApplyResultDto
            {
                AlbumId = albumId,
                TracksWritten = result.TracksWritten,
                TracksSkipped = result.TracksSkipped,
                Cover = result.Cover.ToDto(),
            });
        }

        return ApplyProblem(result.Error, result.RetryAfter);
    }

    /// <summary>
    /// The online part of the picture search of a song: the releases of MusicBrainz the song may be on, each once,
    /// the best first (at most 20). Their front covers come from GetOnlineReleaseCover as previews;
    /// SetTrackCoverFromRelease applies one.
    /// </summary>
    /// <param name="id">Id of the song.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The releases; empty if MusicBrainz knows none.</response>
    /// <response code="404">The song does not exist (code <c>track.not_found</c>).</response>
    /// <response code="409">The online search is switched off (code <c>lookup.disabled</c>).</response>
    /// <response code="503">MusicBrainz cannot be reached or failed (code <c>lookup.unavailable</c>) or limits the
    /// requests for a while (code <c>lookup.rate_limited</c>, with Retry-After if the wait is known).</response>
    [HttpGet("api/v1/tracks/{id:guid}/picture-candidates", Name = "SearchTrackPictureCandidates")]
    [ProducesResponseType<PictureCandidatesDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, LookupRetryAfter)]
    public async Task<ActionResult<PictureCandidatesDto>> SearchTrackPictureCandidatesAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        PictureSearchResult result = await pictures.SearchTrackAsync(id, cancellationToken);
        return result.Status == OnlineSearchStatus.Searched
            ? Ok(result.ToDto())
            : SearchProblem(result.Status, result.RetryAfter, ProblemCodeDto.TrackNotFound);
    }

    /// <summary>
    /// The online part of the picture search of an album: the releases of MusicBrainz that may be the album, each
    /// once, the best first (at most 20). Their front covers come from GetOnlineReleaseCover as previews;
    /// SetAlbumCoverFromRelease applies one.
    /// </summary>
    /// <param name="id">Id of the album.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The releases; empty if MusicBrainz knows none.</response>
    /// <response code="404">The album does not exist (code <c>album.not_found</c>).</response>
    /// <response code="409">The online search is switched off (code <c>lookup.disabled</c>).</response>
    /// <response code="503">MusicBrainz cannot be reached or failed (code <c>lookup.unavailable</c>) or limits the
    /// requests for a while (code <c>lookup.rate_limited</c>, with Retry-After if the wait is known).</response>
    [HttpGet("api/v1/albums/{id:guid}/picture-candidates", Name = "SearchAlbumPictureCandidates")]
    [ProducesResponseType<PictureCandidatesDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, LookupRetryAfter)]
    public async Task<ActionResult<PictureCandidatesDto>> SearchAlbumPictureCandidatesAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        PictureSearchResult result = await pictures.SearchAlbumAsync(id, cancellationToken);
        return result.Status == OnlineSearchStatus.Searched
            ? Ok(result.ToDto())
            : SearchProblem(result.Status, result.RetryAfter, ProblemCodeDto.AlbumNotFound);
    }

    /// <summary>
    /// Sets the front cover of a release from the Cover Art Archive as the picture of a song: decoded and written
    /// anew as JPEG with the name of the song next to it (<c>Song.jpg</c>), the picture it replaces going to the trash
    /// first; in the data folder if the media folder cannot be written. The cover is downloaded first, so a failing
    /// Cover Art Archive changes nothing. The song shows it when its album has no picture.
    /// </summary>
    /// <param name="id">Id of the song.</param>
    /// <param name="request">The release.</param>
    /// <param name="cancellationToken">Aborts the request before anything is written.</param>
    /// <response code="200">Where the picture is kept.</response>
    /// <response code="400">Invalid values (code <c>request.invalid</c>).</response>
    /// <response code="404">The song does not exist (code <c>track.not_found</c>) or the release has no cover (code
    /// <c>lookup.cover_not_found</c>).</response>
    /// <response code="409">The online search is switched off (code <c>lookup.disabled</c>).</response>
    /// <response code="503">The Cover Art Archive cannot be reached or failed (code <c>lookup.unavailable</c>), limits
    /// the requests for a while (code <c>lookup.rate_limited</c>, with Retry-After if the wait is known), or the
    /// picture cannot be stored (code <c>service.unavailable</c> or <c>picture.backup_failed</c>).</response>
    [QueueAutoOrganize(AutoOrganizeTrigger.Cover)]
    [HttpPut("api/v1/tracks/{id:guid}/cover/release", Name = "SetTrackCoverFromRelease")]
    [Consumes("application/json")]
    [ProducesResponseType<LibraryCoverDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, LookupRetryAfter)]
    public Task<ActionResult<LibraryCoverDto>> SetTrackCoverFromReleaseAsync(
        Guid id,
        SetCoverFromReleaseDto request,
        CancellationToken cancellationToken)
    {
        return ApplyPictureAsync(
            LibraryCoverOwner.Track(id),
            request.ReleaseId!.Value,
            ProblemCodeDto.TrackNotFound,
            cancellationToken);
    }

    /// <summary>
    /// Sets the front cover of a release from the Cover Art Archive as the picture of an album: decoded and written
    /// anew as JPEG into the folder of the album (<c>cover.jpg</c>, or <c>Title.album.jpg</c> in a folder shared with
    /// other albums), the picture it replaces going to the trash first; in the data folder if the media folder cannot
    /// be written. The cover is downloaded first, so a failing Cover Art Archive changes nothing.
    /// </summary>
    /// <param name="id">Id of the album.</param>
    /// <param name="request">The release.</param>
    /// <param name="cancellationToken">Aborts the request before anything is written.</param>
    /// <response code="200">Where the picture is kept.</response>
    /// <response code="400">Invalid values (code <c>request.invalid</c>).</response>
    /// <response code="404">The album does not exist (code <c>album.not_found</c>) or the release has no cover (code
    /// <c>lookup.cover_not_found</c>).</response>
    /// <response code="409">The online search is switched off (code <c>lookup.disabled</c>).</response>
    /// <response code="503">The Cover Art Archive cannot be reached or failed (code <c>lookup.unavailable</c>), limits
    /// the requests for a while (code <c>lookup.rate_limited</c>, with Retry-After if the wait is known), or the
    /// picture cannot be stored (code <c>service.unavailable</c> or <c>picture.backup_failed</c>).</response>
    [QueueAutoOrganize(AutoOrganizeTrigger.Cover, album: true)]
    [HttpPut("api/v1/albums/{id:guid}/cover/release", Name = "SetAlbumCoverFromRelease")]
    [Consumes("application/json")]
    [ProducesResponseType<LibraryCoverDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    [RetryAfterHeader(StatusCodes.Status503ServiceUnavailable, LookupRetryAfter)]
    public Task<ActionResult<LibraryCoverDto>> SetAlbumCoverFromReleaseAsync(
        Guid id,
        SetCoverFromReleaseDto request,
        CancellationToken cancellationToken)
    {
        return ApplyPictureAsync(
            LibraryCoverOwner.Album(id),
            request.ReleaseId!.Value,
            ProblemCodeDto.AlbumNotFound,
            cancellationToken);
    }

    private async Task<ActionResult<LibraryCoverDto>> ApplyPictureAsync(
        LibraryCoverOwner owner,
        Guid releaseId,
        ProblemCodeDto notFound,
        CancellationToken cancellationToken)
    {
        PictureApplyResult result = await pictures.ApplyAsync(owner, releaseId, cancellationToken);
        if (result.Saved is { } saved)
        {
            return this.CoverResult(saved, notFound);
        }

        return ApplyProblem(result.Error, result.RetryAfter);
    }

    private ObjectResult SearchProblem(OnlineSearchStatus status, TimeSpan? retryAfter, ProblemCodeDto notFound)
    {
        return status switch
        {
            OnlineSearchStatus.Disabled => this.Problem(ProblemCodeDto.LookupDisabled, StatusCodes.Status409Conflict),
            OnlineSearchStatus.Unavailable =>
                this.Problem(ProblemCodeDto.LookupUnavailable, StatusCodes.Status503ServiceUnavailable),
            OnlineSearchStatus.RateLimited => this.RateLimited(ProblemCodeDto.LookupRateLimited, retryAfter),
            _ => this.Problem(notFound, StatusCodes.Status404NotFound),
        };
    }

    private ObjectResult ApplyProblem(OnlineApplyError? error, TimeSpan? retryAfter)
    {
        return error switch
        {
            OnlineApplyError.Disabled => this.Problem(ProblemCodeDto.LookupDisabled, StatusCodes.Status409Conflict),
            OnlineApplyError.AlbumNotFound => this.Problem(ProblemCodeDto.AlbumNotFound, StatusCodes.Status404NotFound),
            OnlineApplyError.NoAudio => this.Problem(ProblemCodeDto.TrackNoAudio, StatusCodes.Status409Conflict),
            OnlineApplyError.NotWritable => this.Problem(
                ProblemCodeDto.TrackNotWritable,
                StatusCodes.Status409Conflict),
            OnlineApplyError.CoverNotFound =>
                this.Problem(ProblemCodeDto.LookupCoverNotFound, StatusCodes.Status404NotFound),
            OnlineApplyError.Unavailable =>
                this.Problem(ProblemCodeDto.LookupUnavailable, StatusCodes.Status503ServiceUnavailable),
            OnlineApplyError.RateLimited => this.RateLimited(ProblemCodeDto.LookupRateLimited, retryAfter),
            _ => this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound),
        };
    }
}
