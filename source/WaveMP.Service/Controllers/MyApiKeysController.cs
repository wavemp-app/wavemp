using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Users.ApiKeys;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Hubs;
using WaveMP.Service.Mappings;
using WaveMP.Service.Queries;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The personal API keys of the current profile. External tools (e.g. scripts or automations) send a key in the header
/// X-API-Key instead of a session token and act as the profile, limited to the permissions of the key (security
/// scheme <c>ApiKey</c>). The keys are managed with a session only: a key cannot create, list or revoke keys.
/// </summary>
[ApiController]
[Authorize]
[NoApiKey]
[Route("api/v1/me/api-keys")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class MyApiKeysController(IApiKeyService apiKeys, DeviceHubSessionCloser deviceHub)
    : ControllerBase
{
    private const string GetRoute = "GetMyApiKey";

    /// <summary>
    /// Lists the API keys of the current profile, the newest first. The keys themselves are never returned.
    /// </summary>
    /// <param name="offset">Number of keys to skip.</param>
    /// <param name="limit">Maximum number of keys of the page.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of API keys.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet(Name = "ListMyApiKeys")]
    [ProducesResponseType<PageDto<ApiKeyDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<ApiKeyDto>>> ListMyApiKeysAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        Page<ApiKeyView> page = await apiKeys.ListAsync(User.GetUserId(), offset, limit, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return Ok(page.ToDto(key => key.ToDto()));
    }

    /// <summary>
    /// Lists the permissions the current profile may grant its API keys: ReadLibrary, ControlPlayback and
    /// ManageCollection always, Upload if the profile may import files, Admin for admins.
    /// </summary>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The permissions.</response>
    /// <response code="404">The profile was deleted in the meantime (code <c>user.not_found</c>).</response>
    [HttpGet("permissions", Name = "ListMyApiKeyPermissions")]
    [ProducesResponseType<ApiKeyPermissionsDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<ApiKeyPermissionsDto>> ListMyApiKeyPermissionsAsync(
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ApiKeyPermission>? permissions =
            await apiKeys.ListGrantableAsync(User.GetUserId(), cancellationToken);
        if (permissions is null)
        {
            return this.Problem(ProblemCodeDto.UserNotFound, StatusCodes.Status404NotFound);
        }

        Response.Headers.CacheControl = "no-store";
        return Ok(permissions.ToDto());
    }

    /// <summary>
    /// Returns an API key of the current profile; never the key itself.
    /// </summary>
    /// <param name="id">Id of the key.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The API key.</response>
    /// <response code="404">The current profile has no key with this id (code <c>apikey.not_found</c>).</response>
    [HttpGet("{id:guid}", Name = GetRoute)]
    [ProducesResponseType<ApiKeyDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<ApiKeyDto>> GetMyApiKeyAsync(Guid id, CancellationToken cancellationToken)
    {
        ApiKeyView? key = await apiKeys.GetAsync(id, User.GetUserId(), cancellationToken);
        if (key is null)
        {
            return NotFoundProblem();
        }

        Response.Headers.CacheControl = "no-store";
        return Ok(key.ToDto());
    }

    /// <summary>
    /// Creates an API key for the current profile with the permissions it may grant (see ListMyApiKeyPermissions). The
    /// key is returned this once; the server keeps only its hash. A profile has at most 50 keys.
    /// </summary>
    /// <param name="request">Name and permissions of the key.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="201">The new key; Location points to it.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>): a <c>name</c> that is empty after
    /// removing the spaces at its ends (<c>required</c>), longer than 100 characters (<c>max_length</c>) or with
    /// control characters (<c>invalid_format</c>); <c>permissions</c> missing (<c>required</c>), empty
    /// (<c>min_items</c>), with more than 5 entries (<c>max_items</c>), with a permission more than once
    /// (<c>duplicate</c>) or with a permission the profile may not grant (<c>invalid_value</c>).</response>
    /// <response code="404">The profile was deleted in the meantime (code <c>user.not_found</c>).</response>
    /// <response code="409">The profile already has 50 keys (code <c>apikey.limit_reached</c>).</response>
    [HttpPost(Name = "CreateMyApiKey")]
    [Consumes("application/json")]
    [ProducesResponseType<CreatedApiKeyDto>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<CreatedApiKeyDto>> CreateMyApiKeyAsync(
        CreateApiKeyDto request,
        CancellationToken cancellationToken)
    {
        ApiKeyCreateResult result = await apiKeys.CreateAsync(
            new CreateApiKeyCommand(
                User.GetUserId(),
                request.Name,
                [.. request.Permissions.Select(permission => permission.ToEntity())]),
            cancellationToken);
        switch (result.Status)
        {
            case ApiKeyCreateStatus.Created:
                Response.Headers.CacheControl = "no-store";
                return CreatedAtRoute(
                    GetRoute,
                    new { id = result.Key!.Id },
                    new CreatedApiKeyDto { Key = result.Secret!, ApiKey = result.Key.ToDto() });
            case ApiKeyCreateStatus.Invalid:
                ApiKeyValidationError error = result.Error!;
                ModelState.AddValidationError(error.Field, error.Code.ToDto(), error.Min, error.Max);
                return ValidationProblem();
            case ApiKeyCreateStatus.LimitReached:
                return this.Problem(ProblemCodeDto.ApiKeyLimitReached, StatusCodes.Status409Conflict);
            case ApiKeyCreateStatus.UserNotFound:
                return this.Problem(ProblemCodeDto.UserNotFound, StatusCodes.Status404NotFound);
            default:
                throw new InvalidOperationException($"Unknown status {result.Status}.");
        }
    }

    /// <summary>
    /// Revokes an API key of the current profile: requests with it are rejected at once, and the media URLs and
    /// tickets of the real-time connection issued to it end.
    /// </summary>
    /// <param name="id">Id of the key.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The key is revoked.</response>
    /// <response code="404">The current profile has no key with this id (code <c>apikey.not_found</c>).</response>
    [HttpDelete("{id:guid}", Name = "DeleteMyApiKey")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> DeleteMyApiKeyAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await apiKeys.RevokeAsync(id, User.GetUserId(), cancellationToken))
        {
            return NotFoundProblem();
        }

        await deviceHub.CloseSessionAsync(id, cancellationToken);
        return NoContent();
    }

    private ObjectResult NotFoundProblem()
    {
        return this.Problem(ProblemCodeDto.ApiKeyNotFound, StatusCodes.Status404NotFound);
    }
}
