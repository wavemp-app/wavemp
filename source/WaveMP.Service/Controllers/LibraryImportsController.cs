using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using WaveMP.Core.Playlists.LibraryImports;
using WaveMP.Core.Playlists.Options;
using WaveMP.Data.Entities;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.OpenApiTransformers;

namespace WaveMP.Service.Controllers;

/// <summary>
/// Imports the library file of the Apple music app or of iTunes (<c>Library.xml</c>, File, Library, Export Library)
/// for the current profile, so its playlists and statistics come along. Every song of the file is found in the library
/// by the path of its file, else by its normalized title and artist and its duration. The import takes over the
/// playlists (songs without file become wanted songs), the ratings of songs the profile has not rated yet, the play
/// counts and, for admins, the dates added that are earlier. Files are never changed.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1/me")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class LibraryImportsController(ILibraryImportService imports, IOptions<PlaylistOptions> options)
    : ControllerBase
{
    private const int BufferSize = 81_920;

    /// <summary>
    /// Reads a library file as raw bytes (64 MiB at most by default) and tells what an import would take over: the
    /// songs the library has and those it does not have, the ratings, plays and dates added, and the playlists.
    /// Nothing is stored.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">What an import would take over.</response>
    /// <response code="413">The file is too large or has more songs or plays than an import takes (code
    /// <c>libraryimport.too_large</c>).</response>
    /// <response code="422">The file is no library file (code <c>libraryimport.unrecognized</c>) or has no song (code
    /// <c>libraryimport.empty</c>).</response>
    [HttpPost("library-import-previews", Name = "PreviewMyLibraryImport")]
    [DisableRequestSizeLimit]
    [BinaryRequestBody("application/octet-stream")]
    [ProducesResponseType<LibraryImportDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<LibraryImportDto>> PreviewMyLibraryImportAsync(
        CancellationToken cancellationToken = default)
    {
        if (await ReadRequestAsync(cancellationToken) is not { } request)
        {
            return this.Problem(ProblemCodeDto.LibraryImportTooLarge, StatusCodes.Status413PayloadTooLarge);
        }

        return ResultOf(await imports.PreviewAsync(request, cancellationToken));
    }

    /// <summary>
    /// Imports a library file as raw bytes for the current profile. The file is read again, as the library may have
    /// changed since a preview. Ratings, plays and dates added are stored together, then the playlists. Importing the
    /// same file again replaces the plays it took over and leaves out the playlists the profile has by now, so an
    /// import can be repeated. Imported plays are never scrobbled.
    /// </summary>
    /// <param name="playlists">Take over the playlists whose name the profile does not have yet.</param>
    /// <param name="ratings">Take over the ratings of the songs the profile has not rated yet.</param>
    /// <param name="plays">Take over the play counts; all plays of a song carry the time of its last play.</param>
    /// <param name="datesAdded">Move the dates added of the songs to the earlier dates of the file; only for admins,
    /// ignored for other profiles.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">What the import took over.</response>
    /// <response code="404">The profile was deleted in the meantime (code <c>user.not_found</c>).</response>
    /// <response code="413">The file is too large or has more songs or plays than an import takes (code
    /// <c>libraryimport.too_large</c>).</response>
    /// <response code="422">The file is no library file (code <c>libraryimport.unrecognized</c>) or has no song (code
    /// <c>libraryimport.empty</c>).</response>
    [HttpPost("library-imports", Name = "ImportMyLibrary")]
    [DisableRequestSizeLimit]
    [BinaryRequestBody("application/octet-stream")]
    [ProducesResponseType<LibraryImportDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<LibraryImportDto>> ImportMyLibraryAsync(
        [FromQuery] bool playlists = true,
        [FromQuery] bool ratings = true,
        [FromQuery] bool plays = true,
        [FromQuery] bool datesAdded = true,
        CancellationToken cancellationToken = default)
    {
        if (await ReadRequestAsync(cancellationToken) is not { } request)
        {
            return this.Problem(ProblemCodeDto.LibraryImportTooLarge, StatusCodes.Status413PayloadTooLarge);
        }

        LibraryImportSummary summary = await imports.ImportAsync(
            request,
            new LibraryImportParts(playlists, ratings, plays, datesAdded),
            cancellationToken);
        return ResultOf(summary);
    }

    private ActionResult<LibraryImportDto> ResultOf(LibraryImportSummary summary)
    {
        return summary.Status switch
        {
            LibraryImportStatus.Ok => Ok(summary.ToDto()),
            LibraryImportStatus.TooLarge => this.Problem(
                ProblemCodeDto.LibraryImportTooLarge,
                StatusCodes.Status413PayloadTooLarge),
            LibraryImportStatus.Empty => this.Problem(
                ProblemCodeDto.LibraryImportEmpty,
                StatusCodes.Status422UnprocessableEntity),
            _ => this.Problem(ProblemCodeDto.LibraryImportUnrecognized, StatusCodes.Status422UnprocessableEntity),
        };
    }

    /// <summary>
    /// The file of the request body for the current profile, or null as soon as it is longer than an import reads.
    /// </summary>
    private async Task<LibraryImportRequest?> ReadRequestAsync(CancellationToken cancellationToken)
    {
        long maxBytes = options.Value.MaxImportFileBytes;
        if (Request.ContentLength > maxBytes)
        {
            return null;
        }

        await using MemoryStream content = new();
        byte[] buffer = new byte[BufferSize];
        int read;
        while ((read = await Request.Body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (content.Length + read > maxBytes)
            {
                return null;
            }

            content.Write(buffer, 0, read);
        }

        return new LibraryImportRequest(
            User.GetUserId(),
            User.IsInRole(nameof(UserRole.Admin)),
            content.ToArray());
    }
}
