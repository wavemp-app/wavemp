using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using WaveMP.Core.Caching.Covers;
using WaveMP.Core.Images.Covers;
using WaveMP.Core.Images.Options;
using WaveMP.Core.Images.Versions;
using WaveMP.Core.Library.Covers;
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
/// Sets the covers of albums and songs; only admins. The pictures come from GetAlbumCover and GetTrackCover.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class LibraryCoversController(
    ILibraryCoverService covers,
    ITrackOwnCoverService ownCovers,
    ICoverCacheService coverCache,
    IPictureVersions versions,
    IOptions<LibraryImageOptions> options) : ControllerBase
{
    /// <summary>
    /// Returns what a song shows as its cover for the editor of the song: the picture of its album, otherwise its own
    /// cover, otherwise none, and where its own cover comes from (its picture file <c>Song.jpg</c>, its picture kept in
    /// the data folder or the picture embedded in its file).
    /// </summary>
    /// <param name="id">Id of the song.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The cover of the song.</response>
    /// <response code="403">The profile of the session is not an admin.</response>
    /// <response code="404">The song does not exist (code <c>track.not_found</c>).</response>
    [HttpGet("api/v1/tracks/{id:guid}/cover/state", Name = "GetTrackCoverState")]
    [ProducesResponseType<TrackCoverStateDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<TrackCoverStateDto>> GetTrackCoverStateAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        TrackCoverState? state = await ownCovers.GetStateAsync(id, cancellationToken);
        return state is null
            ? this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound)
            : Ok(state.ToDto());
    }

    /// <summary>
    /// Returns the own cover of a song as picture, also while the picture of its album hides it: its picture kept in
    /// the data folder, its picture file with the base name of the song (<c>Song.jpg</c>), otherwise the picture
    /// embedded in its file. Sizes, ETag and caching as with GetTrackCover.
    /// </summary>
    /// <param name="id">Id of the song.</param>
    /// <param name="size">Largest width and height in pixels the client shows the picture with (1 to 4096); the
    /// server rounds it up to 96, 192, 300, 600, 1000 or 2000.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The picture.</response>
    /// <response code="400">Invalid size (code <c>request.invalid</c>).</response>
    /// <response code="403">The profile of the session is not an admin.</response>
    /// <response code="404">The song does not exist (code <c>track.not_found</c>) or has no own cover (code
    /// <c>cover.not_found</c>).</response>
    [HttpGet("api/v1/tracks/{id:guid}/own-cover", Name = "GetTrackOwnCover")]
    [ProducesResponseType<Stream>(
        StatusCodes.Status200OK,
        ImageFormats.Jpeg,
        ImageFormats.Png,
        ImageFormats.WebP,
        ImageFormats.Gif,
        ImageFormats.Bmp)]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> GetTrackOwnCoverAsync(
        Guid id,
        [FromQuery, Range(CoverSizes.MinRequested, CoverSizes.MaxRequested)] int? size = null,
        CancellationToken cancellationToken = default)
    {
        CoverDeliveryResult result = await coverCache.GetTrackOwnCoverAsync(id, size, cancellationToken);
        return this.Cover(result, ProblemCodeDto.TrackNotFound);
    }

    /// <summary>
    /// Keeps the picture embedded in the file of a song as its picture file: it is decoded and written anew as JPEG
    /// with the name of the song next to it (<c>Song.jpg</c>), or kept in the data folder if the folder cannot be
    /// written. The embedded picture stays in the file; WaveMP never writes or removes embedded pictures.
    /// </summary>
    /// <param name="id">Id of the song.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">Where the picture is kept.</response>
    /// <response code="403">The profile of the session is not an admin.</response>
    /// <response code="404">The song does not exist (code <c>track.not_found</c>).</response>
    /// <response code="409">The own cover of the song is no embedded picture (code <c>cover.no_embedded</c>).
    /// </response>
    /// <response code="415">The embedded picture is no JPEG, PNG or WebP picture (code
    /// <c>cover.unsupported_format</c>).</response>
    /// <response code="422">The embedded picture cannot be read or decoded (code <c>cover.unreadable</c>).</response>
    /// <response code="503">Pictures cannot be processed or stored (code <c>service.unavailable</c>), or a picture to
    /// replace could not be copied into the data folder and checked (code <c>picture.backup_failed</c>).</response>
    [QueueAutoOrganize(AutoOrganizeTrigger.Cover)]
    [HttpPost("api/v1/tracks/{id:guid}/cover/embedded", Name = "KeepTrackEmbeddedCover")]
    [ProducesResponseType<LibraryCoverDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<LibraryCoverDto>> KeepTrackEmbeddedCoverAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        LibraryCoverSaveResult result = await ownCovers.KeepEmbeddedAsync(id, cancellationToken);
        return this.CoverResult(result, ProblemCodeDto.TrackNotFound);
    }

    /// <summary>
    /// Sets the cover of an album from the raw bytes of a JPEG, PNG or WebP picture (10 MiB at most by default). The
    /// server decodes the picture and writes it anew as JPEG without its metadata (at most 2000 pixels wide and high)
    /// into the folder of the album: <c>cover.jpg</c> if no other album has songs there, otherwise
    /// <c>Title.album.jpg</c>. The pictures there that would hide it are replaced; each is copied into the data folder
    /// and checked byte by byte first (ListAlbumCoverVersions, RestoreAlbumCoverVersion). If the media folder
    /// cannot be written or has no unambiguous place, the cover is kept in the data folder (<c>storage</c>
    /// DataFolder). Replaces the cover the album showed.
    /// </summary>
    /// <param name="id">Id of the album.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">Where the new cover is kept.</response>
    /// <response code="403">The profile of the session is not an admin.</response>
    /// <response code="404">The album does not exist (code <c>album.not_found</c>).</response>
    /// <response code="413">The picture is too large (code <c>cover.too_large</c>).</response>
    /// <response code="415">The content is not a JPEG, PNG or WebP picture (code
    /// <c>cover.unsupported_format</c>).</response>
    /// <response code="422">The picture cannot be decoded (code <c>cover.unreadable</c>).</response>
    /// <response code="503">Pictures cannot be processed or stored (code <c>service.unavailable</c>), or a picture to
    /// replace could not be copied into the data folder and checked (code <c>picture.backup_failed</c>); nothing
    /// was changed.</response>
    [QueueAutoOrganize(AutoOrganizeTrigger.Cover, album: true)]
    [HttpPut("api/v1/albums/{id:guid}/cover", Name = "SetAlbumCover")]
    [BinaryRequestBody(ImageFormats.Jpeg, ImageFormats.Png, ImageFormats.WebP)]
    [ProducesResponseType<LibraryCoverDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public Task<ActionResult<LibraryCoverDto>> SetAlbumCoverAsync(Guid id, CancellationToken cancellationToken)
    {
        return SetAsync(LibraryCoverOwner.Album(id), ProblemCodeDto.AlbumNotFound, cancellationToken);
    }

    /// <summary>
    /// Sets the own cover of a song from the raw bytes of a JPEG, PNG or WebP picture (10 MiB at most by default). The
    /// server decodes the picture and writes it anew as JPEG without its metadata (at most 2000 pixels wide and high)
    /// with the name of the song next to it (<c>Song.jpg</c>); pictures of the same name are replaced, each copied
    /// into the data folder and checked first (ListTrackCoverVersions, RestoreTrackCoverVersion). If the folder
    /// cannot be written, the cover is kept in the data folder (<c>storage</c>
    /// DataFolder). The song shows it when its album has no picture.
    /// </summary>
    /// <param name="id">Id of the song.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">Where the new cover is kept.</response>
    /// <response code="403">The profile of the session is not an admin.</response>
    /// <response code="404">The song does not exist (code <c>track.not_found</c>).</response>
    /// <response code="413">The picture is too large (code <c>cover.too_large</c>).</response>
    /// <response code="415">The content is not a JPEG, PNG or WebP picture (code
    /// <c>cover.unsupported_format</c>).</response>
    /// <response code="422">The picture cannot be decoded (code <c>cover.unreadable</c>).</response>
    /// <response code="503">Pictures cannot be processed or stored (code <c>service.unavailable</c>), or a picture to
    /// replace could not be copied into the data folder and checked (code <c>picture.backup_failed</c>); nothing
    /// was changed.</response>
    [QueueAutoOrganize(AutoOrganizeTrigger.Cover)]
    [HttpPut("api/v1/tracks/{id:guid}/cover", Name = "SetTrackCover")]
    [BinaryRequestBody(ImageFormats.Jpeg, ImageFormats.Png, ImageFormats.WebP)]
    [ProducesResponseType<LibraryCoverDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public Task<ActionResult<LibraryCoverDto>> SetTrackCoverAsync(Guid id, CancellationToken cancellationToken)
    {
        return SetAsync(LibraryCoverOwner.Track(id), ProblemCodeDto.TrackNotFound, cancellationToken);
    }

    private async Task<ActionResult<LibraryCoverDto>> SetAsync(
        LibraryCoverOwner owner,
        ProblemCodeDto notFound,
        CancellationToken cancellationToken)
    {
        byte[]? content = await Request.ReadLimitedBodyAsync(options.Value.MaxUploadBytes, cancellationToken);
        if (content is null)
        {
            return this.Problem(ProblemCodeDto.CoverTooLarge, StatusCodes.Status413PayloadTooLarge);
        }

        LibraryCoverSaveResult result = await covers.UploadAsync(owner, content, cancellationToken: cancellationToken);
        return this.CoverResult(result, notFound);
    }

    /// <summary>
    /// Lists the earlier covers of an album: the pictures in the place of its cover (the names <c>cover</c> and
    /// <c>Title.album</c> in its folder, any picture extension) that an admin replaced, the latest first. Each was
    /// copied into the data folder of WaveMP and checked byte by byte before it was replaced; only the clean-up of the
    /// library (RemoveLibraryCleanupFiles) removes these copies. Empty if the album has no unambiguous place for a
    /// cover in the media folder.
    /// </summary>
    /// <param name="id">Id of the album.</param>
    /// <param name="offset">Number of earlier covers to skip.</param>
    /// <param name="limit">Maximum number of earlier covers of the page.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of earlier covers.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    /// <response code="403">The profile of the session is not an admin.</response>
    /// <response code="404">The album does not exist (code <c>album.not_found</c>).</response>
    [HttpGet("api/v1/albums/{id:guid}/cover/versions", Name = "ListAlbumCoverVersions")]
    [ProducesResponseType<PageDto<PictureVersionDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<ActionResult<PageDto<PictureVersionDto>>> ListAlbumCoverVersionsAsync(
        Guid id,
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        return ListAsync(PictureOwner.Album(id), offset, limit, ProblemCodeDto.AlbumNotFound, cancellationToken);
    }

    /// <summary>
    /// Lists the earlier own covers of a song: the pictures with the name of the song next to it (any picture
    /// extension) that an admin replaced, the latest first, as ListAlbumCoverVersions.
    /// </summary>
    /// <param name="id">Id of the song.</param>
    /// <param name="offset">Number of earlier covers to skip.</param>
    /// <param name="limit">Maximum number of earlier covers of the page.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of earlier covers.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    /// <response code="403">The profile of the session is not an admin.</response>
    /// <response code="404">The song does not exist (code <c>track.not_found</c>).</response>
    [HttpGet("api/v1/tracks/{id:guid}/cover/versions", Name = "ListTrackCoverVersions")]
    [ProducesResponseType<PageDto<PictureVersionDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<ActionResult<PageDto<PictureVersionDto>>> ListTrackCoverVersionsAsync(
        Guid id,
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        return ListAsync(PictureOwner.Track(id), offset, limit, ProblemCodeDto.TrackNotFound, cancellationToken);
    }

    /// <summary>
    /// Restores an earlier cover of an album (ListAlbumCoverVersions) unchanged, byte for byte, as its cover. This is
    /// a replacement like SetAlbumCover: the pictures in the place of the cover are copied into the data folder and
    /// checked first, so the current cover shows up as an earlier cover and can be restored in turn. The copy that is
    /// restored stays in the data folder.
    /// </summary>
    /// <param name="id">Id of the album.</param>
    /// <param name="versionId">Id of the earlier cover.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">Where the restored cover is kept.</response>
    /// <response code="403">The profile of the session is not an admin.</response>
    /// <response code="404">The album does not exist (code <c>album.not_found</c>), or the earlier cover does not
    /// belong to it or its copy is gone (code <c>picture.version_not_found</c>).</response>
    /// <response code="422">The copy of the earlier cover is damaged (code <c>picture.version_damaged</c>).</response>
    /// <response code="503">The cover cannot be stored (code <c>service.unavailable</c>), or a picture to replace
    /// could not be copied into the data folder and checked (code <c>picture.backup_failed</c>); nothing was
    /// changed.</response>
    [QueueAutoOrganize(AutoOrganizeTrigger.Cover, album: true)]
    [HttpPost(
        "api/v1/albums/{id:guid}/cover/versions/{versionId:guid}/restorations",
        Name = "RestoreAlbumCoverVersion")]
    [ProducesResponseType<LibraryCoverDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<LibraryCoverDto>> RestoreAlbumCoverVersionAsync(
        Guid id,
        Guid versionId,
        CancellationToken cancellationToken)
    {
        LibraryCoverSaveResult result = await covers.RestoreAsync(
            LibraryCoverOwner.Album(id),
            versionId,
            cancellationToken);
        return this.CoverResult(result, ProblemCodeDto.AlbumNotFound);
    }

    /// <summary>
    /// Restores an earlier own cover of a song (ListTrackCoverVersions) unchanged as its cover, as
    /// RestoreAlbumCoverVersion.
    /// </summary>
    /// <param name="id">Id of the song.</param>
    /// <param name="versionId">Id of the earlier cover.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">Where the restored cover is kept.</response>
    /// <response code="403">The profile of the session is not an admin.</response>
    /// <response code="404">The song does not exist (code <c>track.not_found</c>), or the earlier cover does not
    /// belong to it or its copy is gone (code <c>picture.version_not_found</c>).</response>
    /// <response code="422">The copy of the earlier cover is damaged (code <c>picture.version_damaged</c>).</response>
    /// <response code="503">The cover cannot be stored (code <c>service.unavailable</c>), or a picture to replace
    /// could not be copied into the data folder and checked (code <c>picture.backup_failed</c>); nothing was
    /// changed.</response>
    [QueueAutoOrganize(AutoOrganizeTrigger.Cover)]
    [HttpPost(
        "api/v1/tracks/{id:guid}/cover/versions/{versionId:guid}/restorations",
        Name = "RestoreTrackCoverVersion")]
    [ProducesResponseType<LibraryCoverDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<ActionResult<LibraryCoverDto>> RestoreTrackCoverVersionAsync(
        Guid id,
        Guid versionId,
        CancellationToken cancellationToken)
    {
        LibraryCoverSaveResult result = await covers.RestoreAsync(
            LibraryCoverOwner.Track(id),
            versionId,
            cancellationToken);
        return this.CoverResult(result, ProblemCodeDto.TrackNotFound);
    }

    /// <summary>
    /// Returns an earlier picture of an album, a song or an artist (ListAlbumCoverVersions, ListTrackCoverVersions,
    /// ListArtistPictureVersions) as it was in the media folder, after checking the copy against its SHA-256. The
    /// content never changes, so it may be cached.
    /// </summary>
    /// <param name="id">Id of the earlier picture.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The picture.</response>
    /// <response code="403">The profile of the session is not an admin.</response>
    /// <response code="404">The earlier picture does not exist or its copy is gone or damaged (code
    /// <c>picture.version_not_found</c>).</response>
    [HttpGet("api/v1/picture-versions/{id:guid}/picture", Name = "GetPictureVersionPicture")]
    [ProducesResponseType<Stream>(
        StatusCodes.Status200OK,
        ImageFormats.Jpeg,
        ImageFormats.Png,
        ImageFormats.WebP,
        ImageFormats.Gif,
        ImageFormats.Bmp,
        "application/octet-stream")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> GetPictureVersionPictureAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await versions.ReadAsync(id, cancellationToken) is not { } version)
        {
            return this.Problem(ProblemCodeDto.PictureVersionNotFound, StatusCodes.Status404NotFound);
        }

        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return File(version.Content, version.ContentType);
    }

    private async Task<ActionResult<PageDto<PictureVersionDto>>> ListAsync(
        PictureOwner owner,
        int offset,
        int limit,
        ProblemCodeDto notFound,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        IReadOnlyList<PictureVersion>? list = await versions.ListAsync(owner, cancellationToken);
        return list is null
            ? this.Problem(notFound, StatusCodes.Status404NotFound)
            : Ok(list.ToPageDto(offset, limit));
    }
}
