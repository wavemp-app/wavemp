using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Playlists.Imports.Presets;
using WaveMP.Data.Queries;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.Queries;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The presets of the playlist import the current profile can use: the shipped ones, one per export of a known tool
/// whose column layout was checked against its documentation or an example export, and the personal ones the profile
/// saved from a mapping (SaveMyPlaylistImportPreset). A mapping preview applies a preset by its id.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1/me/playlist-import-presets")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class MyPlaylistImportPresetsController(IPlaylistImportPresetService presets) : ControllerBase
{
    public const string GetRoute = "GetMyPlaylistImportPreset";

    /// <summary>
    /// Lists the presets: the shipped ones by name, then the personal ones of the current profile by name.
    /// </summary>
    /// <param name="offset">Number of presets to skip.</param>
    /// <param name="limit">Maximum number of presets of the page.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of presets.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet(Name = "ListMyPlaylistImportPresets")]
    [ProducesResponseType<PageDto<PlaylistImportPresetDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<PlaylistImportPresetDto>>> ListMyPlaylistImportPresetsAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        Page<PlaylistImportPreset> page = await presets.ListAsync(User.GetUserId(), offset, limit, cancellationToken);
        return Ok(page.ToDto(preset => preset.ToDto()));
    }

    /// <summary>
    /// Returns a shipped preset or a personal preset of the current profile.
    /// </summary>
    /// <param name="id">Id of the preset.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The preset.</response>
    /// <response code="404">There is no such preset (code <c>playlist.import_preset_not_found</c>).</response>
    [HttpGet("{id}", Name = GetRoute)]
    [ProducesResponseType<PlaylistImportPresetDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<PlaylistImportPresetDto>> GetMyPlaylistImportPresetAsync(
        [StringLength(64)] string id,
        CancellationToken cancellationToken)
    {
        PlaylistImportPreset? preset = await presets.GetAsync(User.GetUserId(), id, cancellationToken);
        return preset is null ? NotFoundProblem() : Ok(preset.ToDto());
    }

    /// <summary>
    /// Deletes a personal preset of the current profile; shipped presets cannot be deleted.
    /// </summary>
    /// <param name="id">Id of the personal preset.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The preset is deleted.</response>
    /// <response code="404">The profile has no personal preset with this id (code
    /// <c>playlist.import_preset_not_found</c>).</response>
    [HttpDelete("{id:guid}", Name = "DeleteMyPlaylistImportPreset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> DeleteMyPlaylistImportPresetAsync(Guid id, CancellationToken cancellationToken)
    {
        return await presets.DeleteAsync(User.GetUserId(), id, cancellationToken) ? NoContent() : NotFoundProblem();
    }

    private ObjectResult NotFoundProblem()
    {
        return this.Problem(ProblemCodeDto.PlaylistImportPresetNotFound, StatusCodes.Status404NotFound);
    }
}
