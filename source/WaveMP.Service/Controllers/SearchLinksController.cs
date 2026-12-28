using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.SearchLinks.Links;
using WaveMP.Core.SearchLinks.Services;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// "Search on ...": the search pages of a song, an album or a wanted song on music and video services, e.g. to buy or
/// watch it. The server puts artist and title into the address of each service the admin shows (settings
/// <c>GetSearchServiceSettings</c>), in the order of the settings; clients open the addresses in a new browser tab.
/// Only public search pages, no API keys.
/// </summary>
[ApiController]
[Authorize]
[ApiKeyByMethod]
[Route("api/v1")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class SearchLinksController(ISearchLinkService searchLinks) : ControllerBase
{
    /// <summary>
    /// Returns the search pages of a song by its first artist and title.
    /// </summary>
    /// <param name="id">Id of the track.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The search pages.</response>
    /// <response code="404">The track does not exist (code <c>track.not_found</c>).</response>
    [HttpGet("tracks/{id:guid}/search-links", Name = "GetTrackSearchLinks")]
    [ProducesResponseType<SearchLinksDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<SearchLinksDto>> GetTrackSearchLinksAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        SearchLinkSet? links = await searchLinks.ForTrackAsync(id, cancellationToken);
        return links is null
            ? this.Problem(ProblemCodeDto.TrackNotFound, StatusCodes.Status404NotFound)
            : Ok(links.ToDto());
    }

    /// <summary>
    /// Returns the search pages of an album by its album artist and title (the title alone for a compilation).
    /// </summary>
    /// <param name="id">Id of the album.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The search pages.</response>
    /// <response code="404">The album does not exist (code <c>album.not_found</c>).</response>
    [HttpGet("albums/{id:guid}/search-links", Name = "GetAlbumSearchLinks")]
    [ProducesResponseType<SearchLinksDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<SearchLinksDto>> GetAlbumSearchLinksAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        SearchLinkSet? links = await searchLinks.ForAlbumAsync(id, cancellationToken);
        return links is null
            ? this.Problem(ProblemCodeDto.AlbumNotFound, StatusCodes.Status404NotFound)
            : Ok(links.ToDto());
    }

    /// <summary>
    /// Returns the search pages of a wanted song by its artists and title as imported, for admins only.
    /// </summary>
    /// <param name="id">Id of the wanted song.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The search pages.</response>
    /// <response code="403">The profile is no admin (code <c>auth.forbidden</c>).</response>
    /// <response code="404">The wanted song does not exist (any more) (code <c>wanted.not_found</c>).</response>
    [HttpGet("wanted-tracks/{id:guid}/search-links", Name = "GetWantedTrackSearchLinks")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType<SearchLinksDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<SearchLinksDto>> GetWantedTrackSearchLinksAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        SearchLinkSet? links = await searchLinks.ForWantedTrackAsync(id, cancellationToken);
        return links is null
            ? this.Problem(ProblemCodeDto.WantedTrackNotFound, StatusCodes.Status404NotFound)
            : Ok(links.ToDto());
    }
}
