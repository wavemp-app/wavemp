using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.Playlists.Options;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.OpenApiTransformers;

namespace WaveMP.Service.Controllers;

/// <summary>
/// Imports playlists of other players and services into the playlists of the current profile. Every profile imports
/// its own. A song the library has is found by its title and artist, plus album and duration if known, or by the path
/// of its file; a song the library does not have becomes a wanted song without file at its position, which a scan
/// that finds the file attaches to it.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1/me")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class PlaylistImportsController(IPlaylistImportService imports, IOptions<PlaylistOptions> options)
    : ControllerBase
{
    private const int BufferSize = 81_920;

    /// <summary>
    /// Reads the playlists of a file as raw bytes (M3U, M3U8, CSV with a header line, e.g. the export of a playlist
    /// export tool, or the XML export of the library of the Apple music app; 64 MiB at most by default) and tells for
    /// each song whether the library has it. Nothing is stored; the client imports the playlists the user picked.
    /// </summary>
    /// <param name="fileName">Name of the file; the name of a playlist the file does not name, and a hint to the
    /// format.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The playlists of the file.</response>
    /// <response code="400">Invalid file name (code <c>request.invalid</c>).</response>
    /// <response code="413">The file is too large or has more playlists or songs than an import takes (code
    /// <c>playlist.import_too_large</c>).</response>
    /// <response code="422">The file is no playlist an import reads (code <c>playlist.import_unrecognized</c>) or has
    /// no song (code <c>playlist.import_empty</c>).</response>
    [HttpPost("playlist-import-previews", Name = "PreviewMyPlaylistImport")]
    [DisableRequestSizeLimit]
    [BinaryRequestBody("application/octet-stream")]
    [ProducesResponseType<PlaylistImportPreviewDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<PlaylistImportPreviewDto>> PreviewMyPlaylistImportAsync(
        [FromQuery, StringLength(1024)] string? fileName = null,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        long maxBytes = options.Value.MaxImportFileBytes;
        if (Request.ContentLength > maxBytes)
        {
            return this.Problem(ProblemCodeDto.PlaylistImportTooLarge, StatusCodes.Status413PayloadTooLarge);
        }

        byte[]? content = await ReadBodyAsync(maxBytes, cancellationToken);
        if (content is null)
        {
            return this.Problem(ProblemCodeDto.PlaylistImportTooLarge, StatusCodes.Status413PayloadTooLarge);
        }

        PlaylistImportPreview preview = await imports.PreviewAsync(content, fileName, cancellationToken);
        return preview.Status switch
        {
            PlaylistFileStatus.Ok => Ok(preview.ToDto()),
            PlaylistFileStatus.TooLarge => this.Problem(
                ProblemCodeDto.PlaylistImportTooLarge,
                StatusCodes.Status413PayloadTooLarge),
            PlaylistFileStatus.Empty => this.Problem(
                ProblemCodeDto.PlaylistImportEmpty,
                StatusCodes.Status422UnprocessableEntity),
            _ => this.Problem(ProblemCodeDto.PlaylistImportUnrecognized, StatusCodes.Status422UnprocessableEntity),
        };
    }

    /// <summary>
    /// Creates the playlists for the current profile, all or none. The songs are found in the library again (the
    /// library may have changed since a preview); a song without file becomes a wanted song, or the wanted song of an
    /// earlier import of any profile. Also the way for clients that read playlists themselves, e.g. from a service
    /// the device is connected to. A playlist with a source (a playlist of a streaming service, as
    /// PreviewSpotifyPlaylistImport and PreviewAppleMusicPlaylistImport name it) whose earlier import created a
    /// playlist of the profile updates that playlist instead: its name, and its songs and their order as the service
    /// has them now (new songs are added, removed ones removed).
    /// </summary>
    /// <param name="request">The playlists.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="201">The new and updated playlists (updated true); Location points to the first.</response>
    /// <response code="400">The request is invalid, e.g. a playlist without songs, a song without title or two
    /// playlists of the same source (code <c>request.invalid</c>).</response>
    /// <response code="404">The profile was deleted in the meantime (code <c>user.not_found</c>).</response>
    /// <response code="409">A playlist has more songs than a playlist may have (code <c>playlist.full</c>).</response>
    /// <response code="413">More playlists or songs than an import takes (code
    /// <c>playlist.import_too_large</c>).</response>
    [HttpPost("playlist-imports", Name = "ImportMyPlaylists")]
    [Consumes("application/json")]
    [RequestSizeLimit(128 * 1024 * 1024)]
    [ProducesResponseType<PlaylistImportDto>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    public async Task<ActionResult<PlaylistImportDto>> ImportMyPlaylistsAsync(
        ImportPlaylistsDto request,
        CancellationToken cancellationToken)
    {
        PlaylistImportResult result = await imports.ImportAsync(
            User.GetUserId(),
            [.. request.Playlists.Select(playlist => playlist.ToEntity())],
            cancellationToken);
        switch (result.Status)
        {
            case PlaylistImportStatus.Ok:
                PlaylistImportDto dto = result.ToDto();
                return CreatedAtRoute(
                    "GetMyPlaylist",
                    new { id = dto.Playlists[0].Playlist.Id },
                    dto);
            case PlaylistImportStatus.InvalidName or PlaylistImportStatus.InvalidSource:
                ModelState.AddValidationError("playlists", ValidationErrorCodeDto.InvalidValue);
                return ValidationProblem();
            case PlaylistImportStatus.Empty or PlaylistImportStatus.InvalidSong:
                ModelState.AddValidationError("playlists", ValidationErrorCodeDto.Required);
                return ValidationProblem();
            case PlaylistImportStatus.Full:
                return this.Problem(ProblemCodeDto.PlaylistFull, StatusCodes.Status409Conflict);
            default:
                return this.Problem(ProblemCodeDto.PlaylistImportTooLarge, StatusCodes.Status413PayloadTooLarge);
        }
    }

    /// <summary>
    /// Reads the request body, or returns null as soon as it is longer than <paramref name="maxBytes"/>.
    /// </summary>
    private async Task<byte[]?> ReadBodyAsync(long maxBytes, CancellationToken cancellationToken)
    {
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

        return content.ToArray();
    }
}
