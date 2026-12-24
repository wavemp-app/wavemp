using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Users.ApiKeys;
using WaveMP.Data.Queries;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Hubs;
using WaveMP.Service.Mappings;
using WaveMP.Service.Queries;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The personal API keys of all profiles, for admins only: the admin sees every key and revokes keys. Only with a
/// session, never with an API key.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[NoApiKey]
[Route("api/v1/api-keys")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class ApiKeysController(IApiKeyService apiKeys, DeviceHubSessionCloser deviceHub)
    : ControllerBase
{
    /// <summary>
    /// Lists the API keys of all profiles, by name of the profile, then the newest first. The keys themselves are
    /// never returned.
    /// </summary>
    /// <param name="offset">Number of keys to skip.</param>
    /// <param name="limit">Maximum number of keys of the page.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of API keys.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet(Name = "ListApiKeys")]
    [ProducesResponseType<PageDto<ApiKeyDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<ApiKeyDto>>> ListApiKeysAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        Page<ApiKeyView> page = await apiKeys.ListAsync(null, offset, limit, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return Ok(page.ToDto(key => key.ToDto()));
    }

    /// <summary>
    /// Revokes the API key of any profile: requests with it are rejected at once, and the media URLs and tickets of the
    /// real-time connection issued to it end.
    /// </summary>
    /// <param name="id">Id of the key.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The key is revoked.</response>
    /// <response code="404">There is no key with this id (code <c>apikey.not_found</c>).</response>
    [HttpDelete("{id:guid}", Name = "DeleteApiKey")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> DeleteApiKeyAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await apiKeys.RevokeAsync(id, cancellationToken: cancellationToken))
        {
            return this.Problem(ProblemCodeDto.ApiKeyNotFound, StatusCodes.Status404NotFound);
        }

        await deviceHub.CloseSessionAsync(id, cancellationToken);
        return NoContent();
    }
}
