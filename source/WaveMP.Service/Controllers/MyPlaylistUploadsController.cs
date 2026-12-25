using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.Playlists.Imports.Presets;
using WaveMP.Core.Playlists.Imports.Uploads;
using WaveMP.Core.Playlists.Options;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.OpenApiTransformers;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The general playlist import in steps, for files of any source: the profile uploads a file once (a table: CSV with
/// any separator, TSV or JSON; or a playlist: M3U, M3U8, WPL, ZPL, ASX, PLS, B4S, XSPF, JSPF, the XML export of the
/// Apple music app). For a table the server returns its columns with samples and proposes a mapping to the fields of
/// WaveMP, by a preset that recognizes the table or by the names of its columns; the client changes the mapping and
/// shows the first songs of each mapping preview. The import preview then tells for each song whether the library has
/// it, and the import creates the playlists (ImportMyPlaylists). A playlist of a fixed format needs no mapping and goes
/// straight to the import preview. The server keeps the file in memory for an hour after its last use; after that, or
/// after a restart, the client uploads it again.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1/me/playlist-uploads")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class MyPlaylistUploadsController(IPlaylistUploadService uploads, IOptions<PlaylistOptions> options)
    : ControllerBase
{
    private const string GetRoute = "GetMyPlaylistUpload";

    /// <summary>
    /// Uploads a playlist file as raw bytes (64 MiB at most by default) and reads it. For a table the response holds
    /// the proposed mapping; a playlist of a fixed format has none.
    /// </summary>
    /// <param name="fileName">Name of the file; the name of a playlist the file does not name, and a hint to the
    /// format (.tsv, .m3u, .zpl).</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="201">The kept file; Location points to it.</response>
    /// <response code="400">Invalid file name (code <c>request.invalid</c>).</response>
    /// <response code="413">The file is too large or has more playlists or songs than an import takes (code
    /// <c>playlist.import_too_large</c>).</response>
    /// <response code="422">The file is none of the formats (code <c>playlist.import_unrecognized</c>) or has no song
    /// (code <c>playlist.import_empty</c>).</response>
    [HttpPost(Name = "UploadMyPlaylistFile")]
    [DisableRequestSizeLimit]
    [BinaryRequestBody("application/octet-stream")]
    [ProducesResponseType<PlaylistUploadDto>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<PlaylistUploadDto>> UploadMyPlaylistFileAsync(
        [FromQuery, StringLength(1024)] string? fileName = null,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        byte[]? content = await Request.ReadLimitedBodyAsync(options.Value.MaxImportFileBytes, cancellationToken);
        if (content is null)
        {
            return this.Problem(ProblemCodeDto.PlaylistImportTooLarge, StatusCodes.Status413PayloadTooLarge);
        }

        PlaylistUploadResult result = await uploads.UploadAsync(User.GetUserId(), content, fileName, cancellationToken);
        if (result.Status != PlaylistFileStatus.Ok)
        {
            return FileProblem(result.Status);
        }

        Response.Headers.CacheControl = "no-store";
        return CreatedAtRoute(
            GetRoute,
            new { id = result.Upload!.Id },
            result.Upload.ToDto(result.Format!.Value, result.Mapping));
    }

    /// <summary>
    /// Returns an uploaded file of the current profile with its proposed mapping, and keeps it longer.
    /// </summary>
    /// <param name="id">Id of the upload.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The kept file.</response>
    /// <response code="404">There is no such upload (code <c>playlist.upload_not_found</c>).</response>
    [HttpGet("{id:guid}", Name = GetRoute)]
    [ProducesResponseType<PlaylistUploadDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<PlaylistUploadDto>> GetMyPlaylistUploadAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        PlaylistUploadResult? result = await uploads.GetAsync(User.GetUserId(), id, cancellationToken);
        if (result?.Upload is null)
        {
            return UploadNotFound();
        }

        Response.Headers.CacheControl = "no-store";
        return Ok(result.Upload.ToDto(result.Format!.Value, result.Mapping));
    }

    /// <summary>
    /// Reads the table of an uploaded file with a mapping, for the live preview of the mapping: its columns with
    /// samples and the field each fills, the first songs and whether the mapping can be imported. Nothing is stored.
    /// </summary>
    /// <param name="id">Id of the upload.</param>
    /// <param name="request">Separator, header line and mapping, or a preset; all optional.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The table with the mapping.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>).</response>
    /// <response code="404">There is no such upload (code <c>playlist.upload_not_found</c>) or preset (code
    /// <c>playlist.import_preset_not_found</c>).</response>
    /// <response code="409">The upload is a playlist of a fixed format without columns (code
    /// <c>playlist.upload_not_a_table</c>).</response>
    [HttpPost("{id:guid}/mapping-previews", Name = "PreviewMyPlaylistMapping")]
    [Consumes("application/json")]
    [ProducesResponseType<PlaylistMappingDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<PlaylistMappingDto>> PreviewMyPlaylistMappingAsync(
        Guid id,
        PlaylistMappingRequestDto request,
        CancellationToken cancellationToken)
    {
        PlaylistMappingResult result = await uploads.MapAsync(
            User.GetUserId(),
            id,
            request.ToEntity(),
            cancellationToken);
        return result.Status == PlaylistUploadStatus.Ok
            ? Ok(result.View!.ToDto())
            : UploadProblem(result.Status);
    }

    /// <summary>
    /// Reads the playlists of an uploaded file, a table with the mapping of the request, and tells for each song
    /// whether the library has it. Nothing is stored; the client imports the playlists the user picked
    /// (ImportMyPlaylists).
    /// </summary>
    /// <param name="id">Id of the upload.</param>
    /// <param name="request">Separator, header line and mapping, or a preset; all optional, and ignored for a
    /// playlist of a fixed format.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The playlists of the file.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>).</response>
    /// <response code="404">There is no such upload (code <c>playlist.upload_not_found</c>) or preset (code
    /// <c>playlist.import_preset_not_found</c>).</response>
    /// <response code="413">More playlists or songs than an import takes (code
    /// <c>playlist.import_too_large</c>).</response>
    /// <response code="422">The mapping cannot be imported (code <c>playlist.import_mapping_invalid</c>), or the file
    /// has no song (code <c>playlist.import_empty</c>).</response>
    [HttpPost("{id:guid}/import-previews", Name = "PreviewMyPlaylistUploadImport")]
    [Consumes("application/json")]
    [ProducesResponseType<PlaylistImportPreviewDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<PlaylistImportPreviewDto>> PreviewMyPlaylistUploadImportAsync(
        Guid id,
        PlaylistMappingRequestDto request,
        CancellationToken cancellationToken)
    {
        PlaylistUploadPreviewResult result = await uploads.PreviewAsync(
            User.GetUserId(),
            id,
            request.ToEntity(),
            cancellationToken);
        if (result.Status != PlaylistUploadStatus.Ok)
        {
            return UploadProblem(result.Status);
        }

        PlaylistImportPreview preview = result.Preview!;
        return preview.Status == PlaylistFileStatus.Ok ? Ok(preview.ToDto()) : FileProblem(preview.Status);
    }

    /// <summary>
    /// Saves the mapping of the table of an uploaded file as a personal preset of the current profile: the mapped
    /// columns by their names (by their numbers without header line), with separator and header line. A profile has at
    /// most 50 presets.
    /// </summary>
    /// <param name="id">Id of the upload.</param>
    /// <param name="request">Name and mapping of the preset.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="201">The new preset; Location points to it.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>): a <c>name</c> that is empty
    /// (<c>required</c>), longer than 100 characters (<c>max_length</c>) or with control characters
    /// (<c>invalid_format</c>), or <c>columns</c> without a title (<c>required</c>).</response>
    /// <response code="404">There is no such upload (code <c>playlist.upload_not_found</c>) or preset (code
    /// <c>playlist.import_preset_not_found</c>), or the profile was deleted (code <c>user.not_found</c>).</response>
    /// <response code="409">The upload is no table (code <c>playlist.upload_not_a_table</c>), or the profile already
    /// has 50 presets (code <c>playlist.import_preset_limit_reached</c>).</response>
    [HttpPost("{id:guid}/presets", Name = "SaveMyPlaylistImportPreset")]
    [Consumes("application/json")]
    [ProducesResponseType<PlaylistImportPresetDto>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<PlaylistImportPresetDto>> SaveMyPlaylistImportPresetAsync(
        Guid id,
        SavePlaylistImportPresetDto request,
        CancellationToken cancellationToken)
    {
        PresetCreateResult result = await uploads.SavePresetAsync(
            User.GetUserId(),
            id,
            request.Name,
            request.Mapping.ToEntity(),
            cancellationToken);
        switch (result.Status)
        {
            case PresetCreateStatus.Created:
                return CreatedAtRoute(
                    MyPlaylistImportPresetsController.GetRoute,
                    new { id = result.Preset!.Id },
                    result.Preset.ToDto());
            case PresetCreateStatus.Invalid:
                string field = result.Field == PresetCreateResult.ColumnsField ? "mapping.columns" : "name";
                ModelState.AddValidationError(field, result.Code!.Value.ToDto(), max: result.Max);
                return ValidationProblem();
            case PresetCreateStatus.LimitReached:
                return this.Problem(ProblemCodeDto.PlaylistImportPresetLimitReached, StatusCodes.Status409Conflict);
            case PresetCreateStatus.UserNotFound:
                return this.Problem(ProblemCodeDto.UserNotFound, StatusCodes.Status404NotFound);
            case PresetCreateStatus.UploadNotFound:
                return UploadNotFound();
            case PresetCreateStatus.PresetNotFound:
                return this.Problem(ProblemCodeDto.PlaylistImportPresetNotFound, StatusCodes.Status404NotFound);
            default:
                return this.Problem(ProblemCodeDto.PlaylistUploadNotATable, StatusCodes.Status409Conflict);
        }
    }

    /// <summary>
    /// Removes an uploaded file of the current profile, e.g. when the import dialog closes.
    /// </summary>
    /// <param name="id">Id of the upload.</param>
    /// <response code="204">The file is removed.</response>
    /// <response code="404">There is no such upload (code <c>playlist.upload_not_found</c>).</response>
    [HttpDelete("{id:guid}", Name = "DeleteMyPlaylistUpload")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public IActionResult DeleteMyPlaylistUpload(Guid id)
    {
        return uploads.Remove(User.GetUserId(), id) ? NoContent() : UploadNotFound();
    }

    private ObjectResult UploadNotFound()
    {
        return this.Problem(ProblemCodeDto.PlaylistUploadNotFound, StatusCodes.Status404NotFound);
    }

    private ObjectResult UploadProblem(PlaylistUploadStatus status)
    {
        return status switch
        {
            PlaylistUploadStatus.NotFound => UploadNotFound(),
            PlaylistUploadStatus.PresetNotFound => this.Problem(
                ProblemCodeDto.PlaylistImportPresetNotFound,
                StatusCodes.Status404NotFound),
            _ => this.Problem(ProblemCodeDto.PlaylistUploadNotATable, StatusCodes.Status409Conflict),
        };
    }

    private ObjectResult FileProblem(PlaylistFileStatus status)
    {
        return status switch
        {
            PlaylistFileStatus.TooLarge => this.Problem(
                ProblemCodeDto.PlaylistImportTooLarge,
                StatusCodes.Status413PayloadTooLarge),
            PlaylistFileStatus.Empty => this.Problem(
                ProblemCodeDto.PlaylistImportEmpty,
                StatusCodes.Status422UnprocessableEntity),
            PlaylistFileStatus.InvalidMapping => this.Problem(
                ProblemCodeDto.PlaylistImportMappingInvalid,
                StatusCodes.Status422UnprocessableEntity),
            _ => this.Problem(ProblemCodeDto.PlaylistImportUnrecognized, StatusCodes.Status422UnprocessableEntity),
        };
    }
}
