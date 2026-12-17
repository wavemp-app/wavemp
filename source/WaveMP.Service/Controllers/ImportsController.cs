using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Imports.Folders;
using WaveMP.Core.Imports.Options;
using WaveMP.Core.Imports.Services;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Filters;
using WaveMP.Service.Mappings;
using WaveMP.Service.OpenApiTransformers;
using WaveMP.Service.Queries;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The import pipeline, the one way into the library for new audio and video files, for admins and the profiles the
/// admin allowed it (permission ImportFiles of the session). A file is uploaded whole as multipart form or, for large
/// files such as videos, in parts: CreateImportUpload names the file and its size, AppendImportUpload sends the parts
/// in order and can go on after an interruption at the received bytes. A complete file waits for the pipeline, which
/// checks it (unsupported, broken and protected files are rejected), reads its tags, places it in the first active
/// media source with the layout template of the organizer, looks for a song that is already in the library, moves it
/// there, adds it (its song starts unreviewed, so it is listed in the review inbox) and looks up its metadata in the
/// online services, one file at a time. Progress and result of each file come from GetImport and ListImports and, for
/// the profile that imported the file, from the message ImportChanged of the real-time connection (asyncapi.yaml).
/// Admins see the imports of all profiles, other profiles their own. Files dropped into the watched import folder go
/// through the same pipeline (origin Folder, imports without a profile that only admins see); files that are not
/// imported go into its folder _failed with a text file that names the reason (GetImportFolder).
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.ImportFiles)]
[Route("api/v1/imports")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class ImportsController(IImportService imports, IImportFolderService importFolder) : ControllerBase
{
    private const string GetImportRoute = "GetImport";

    /// <summary>
    /// Uploads one or more whole audio or video files as multipart/form-data (each in a field <c>files</c>; 100 files
    /// and 1 GiB together at most). Each file becomes an import of its own: a file whose extension the library does not
    /// use as audio or video is rejected at once (status Rejected, code <c>unsupported_format</c>), the others wait for
    /// the pipeline.
    /// </summary>
    /// <param name="request">The files.</param>
    /// <param name="cancellationToken">Aborts the request; files not yet received are not imported.</param>
    /// <response code="200">The imports of the files, in their order.</response>
    /// <response code="400">No file, or more than 100 files (<c>files</c>: <c>required</c>, <c>max_length</c>;
    /// code <c>request.invalid</c>).</response>
    /// <response code="413">The request is larger than 1 GiB (code <c>import.too_large</c>).</response>
    [HttpPost(Name = "UploadImportFiles")]
    [Consumes("multipart/form-data")]
    [ImportUploadLimit]
    [RequestFormLimits(
        MultipartBodyLengthLimit = ImportLimits.MaxMultipartBytes + UploadLimitAttribute.MultipartOverheadBytes)]
    [ProducesResponseType<ImportBatchDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    public async Task<ActionResult<ImportBatchDto>> UploadImportFilesAsync(
        [FromForm] UploadImportFilesDto request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<IFormFile> files = request.Files ?? [];
        if (files.Count == 0)
        {
            ModelState.AddValidationError("files", ValidationErrorCodeDto.Required);
            return ValidationProblem();
        }

        if (files.Count > ImportLimits.MaxFilesPerRequest)
        {
            ModelState.AddValidationError(
                "files",
                ValidationErrorCodeDto.MaxLength,
                max: ImportLimits.MaxFilesPerRequest);
            return ValidationProblem();
        }

        List<ImportDto> items = [];
        foreach (IFormFile file in files)
        {
            await using Stream content = file.OpenReadStream();
            ImportItem item = await imports.UploadFileAsync(
                User.GetUserId(),
                file.FileName,
                content,
                cancellationToken);
            items.Add(item.ToDto());
        }

        return Ok(new ImportBatchDto { Items = items });
    }

    /// <summary>
    /// Starts an upload of a file in parts, e.g. for a large video. The parts follow through AppendImportUpload.
    /// </summary>
    /// <param name="request">The name and size of the file.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="201">The import, which waits for the parts; Location points to it.</response>
    /// <response code="400">The name or the size is missing or invalid (code <c>request.invalid</c>).</response>
    /// <response code="413">The file is larger than an import takes (code <c>import.too_large</c>).</response>
    /// <response code="415">The library does not use files with this extension as audio or video (code
    /// <c>import.unsupported_format</c>).</response>
    [HttpPost("uploads", Name = "CreateImportUpload")]
    [Consumes("application/json")]
    [ProducesResponseType<ImportDto>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<ActionResult<ImportDto>> CreateImportUploadAsync(
        CreateImportUploadDto request,
        CancellationToken cancellationToken)
    {
        ImportStartResult result = await imports.StartUploadAsync(
            User.GetUserId(),
            request.FileName,
            request.SizeBytes,
            cancellationToken);
        switch (result.Status)
        {
            case ImportStartStatus.Started:
                return CreatedAtRoute(GetImportRoute, new { id = result.Item!.Id }, result.Item.ToDto());
            case ImportStartStatus.InvalidFileName:
                ModelState.AddValidationError("fileName", ValidationErrorCodeDto.InvalidValue);
                return ValidationProblem();
            case ImportStartStatus.TooLarge:
                return this.Problem(ProblemCodeDto.ImportTooLarge, StatusCodes.Status413PayloadTooLarge);
            default:
                return this.Problem(
                    ProblemCodeDto.ImportUnsupportedFormat,
                    StatusCodes.Status415UnsupportedMediaType);
        }
    }

    /// <summary>
    /// Sends the next part of an upload in parts as raw bytes (64 MiB at most). The part must start at the received
    /// bytes of the import (<c>offset</c>); after an interruption, GetImport tells where to go on, and a part sent
    /// again replaces the bytes from its offset. The import waits for the pipeline as soon as the file is complete.
    /// </summary>
    /// <param name="id">Id of the import.</param>
    /// <param name="offset">Position of the part in the file: the received bytes of the import.</param>
    /// <param name="cancellationToken">Aborts the request; the part is dropped and can be sent again.</param>
    /// <response code="200">The import after the part.</response>
    /// <response code="400">The offset is missing or negative (code <c>request.invalid</c>).</response>
    /// <response code="404">There is no import with this id that the profile may see (code
    /// <c>import.not_found</c>).</response>
    /// <response code="409">The part does not start at the received bytes (<c>import.offset_mismatch</c>) or the import
    /// takes no more parts (<c>import.not_uploading</c>).</response>
    /// <response code="413">The part is larger than 64 MiB or goes beyond the size of the file (code
    /// <c>import.too_large</c>).</response>
    [HttpPatch("{id:guid}/content", Name = "AppendImportUpload")]
    [RequestSizeLimit(ImportLimits.MaxChunkBytes)]
    [BinaryRequestBody("application/octet-stream")]
    [ProducesResponseType<ImportDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    public async Task<ActionResult<ImportDto>> AppendImportUploadAsync(
        Guid id,
        [FromQuery, Required, Range(0, long.MaxValue)] long? offset,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        if (Request.ContentLength > ImportLimits.MaxChunkBytes)
        {
            return this.Problem(ProblemCodeDto.ImportTooLarge, StatusCodes.Status413PayloadTooLarge);
        }

        ImportAppendResult result = await imports.AppendAsync(
            id,
            Viewer(),
            offset!.Value,
            Request.Body,
            cancellationToken);
        return result.Status switch
        {
            ImportAppendStatus.Appended => Ok(result.Item!.ToDto()),
            ImportAppendStatus.NotFound => this.Problem(ProblemCodeDto.ImportNotFound, StatusCodes.Status404NotFound),
            ImportAppendStatus.OffsetMismatch => this.Problem(
                ProblemCodeDto.ImportOffsetMismatch,
                StatusCodes.Status409Conflict),
            ImportAppendStatus.NotUploading => this.Problem(
                ProblemCodeDto.ImportNotUploading,
                StatusCodes.Status409Conflict),
            _ => this.Problem(ProblemCodeDto.ImportTooLarge, StatusCodes.Status413PayloadTooLarge),
        };
    }

    /// <summary>
    /// Lists the imports, the newest first: of all profiles for admins (only their own with <c>mine</c>), otherwise
    /// the own ones. Finished imports stay in the list for 30 days by default.
    /// </summary>
    /// <param name="offset">Number of imports to skip.</param>
    /// <param name="limit">Maximum number of imports of the page.</param>
    /// <param name="status">Only imports with this status.</param>
    /// <param name="mine">Only the imports of the current profile; for admins, who see all otherwise.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of imports.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet(Name = "ListImports")]
    [ProducesResponseType<PageDto<ImportDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<ImportDto>>> ListImportsAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        [FromQuery] ImportStatusDto? status = null,
        [FromQuery] bool mine = false,
        CancellationToken cancellationToken = default)
    {
        this.ValidateEnum(status, nameof(status));
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        Page<ImportItem> page = await imports.ListAsync(
            Viewer(),
            offset,
            limit,
            mine,
            status is { } value ? [value.ToEntity()] : [],
            cancellationToken);
        return Ok(page.ToDto(item => item.ToDto()));
    }

    /// <summary>
    /// Returns an import with its progress and result.
    /// </summary>
    /// <param name="id">Id of the import.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The import.</response>
    /// <response code="404">There is no import with this id that the profile may see (code
    /// <c>import.not_found</c>).</response>
    [HttpGet("{id:guid}", Name = GetImportRoute)]
    [ProducesResponseType<ImportDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<ImportDto>> GetImportAsync(Guid id, CancellationToken cancellationToken)
    {
        return await imports.GetAsync(id, Viewer(), cancellationToken) is { } item
            ? Ok(item.ToDto())
            : this.Problem(ProblemCodeDto.ImportNotFound, StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// Removes an import from the list. An upload that is not complete or a file that waits for the pipeline is
    /// canceled and its received bytes are deleted; a file already in the library stays there.
    /// </summary>
    /// <param name="id">Id of the import.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The import is removed.</response>
    /// <response code="404">There is no import with this id that the profile may see (code
    /// <c>import.not_found</c>).</response>
    /// <response code="409">The pipeline works on the file (code <c>import.in_progress</c>).</response>
    [HttpDelete("{id:guid}", Name = "DeleteImport")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> DeleteImportAsync(Guid id, CancellationToken cancellationToken)
    {
        return await imports.RemoveAsync(id, Viewer(), cancellationToken) switch
        {
            ImportRemoveStatus.Removed => NoContent(),
            ImportRemoveStatus.NotFound => this.Problem(ProblemCodeDto.ImportNotFound, StatusCodes.Status404NotFound),
            _ => this.Problem(ProblemCodeDto.ImportInProgress, StatusCodes.Status409Conflict),
        };
    }

    /// <summary>
    /// Returns the state of the watched import folder (IMPORT_PATH, /import in the container), for admins: whether it
    /// takes files, whether the file system reports new files, how many of its files wait for the pipeline and how many
    /// lie in its folder _failed. Its files appear in ListImports with the origin Folder.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The state of the import folder.</response>
    [HttpGet("folder", Name = "GetImportFolder")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType<ImportFolderStatusDto>(StatusCodes.Status200OK, "application/json")]
    public async Task<ActionResult<ImportFolderStatusDto>> GetImportFolderAsync(CancellationToken cancellationToken)
    {
        ImportFolderStatus status = await importFolder.GetStatusAsync(cancellationToken);
        return Ok(status.ToDto());
    }

    /// <summary>
    /// Has WaveMP look into the import folder at once instead of after the polling interval, for admins. Files are
    /// taken once their size stayed the same for a few seconds.
    /// </summary>
    /// <response code="202">The import folder is looked into; Location points to its state.</response>
    [HttpPost("folder/checks", Name = "CheckImportFolder")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public IActionResult CheckImportFolder()
    {
        importFolder.RequestCheck();
        return AcceptedAtRoute("GetImportFolder", routeValues: null, value: null);
    }

    private ImportViewer Viewer()
    {
        return new ImportViewer(User.GetUserId(), User.IsInRole(nameof(UserRole.Admin)));
    }
}
