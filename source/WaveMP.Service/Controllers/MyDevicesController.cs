using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Devices.Devices;
using WaveMP.Core.Devices.Themes;
using WaveMP.Core.Devices.Validations;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Mappings;
using WaveMP.Service.Queries;

namespace WaveMP.Service.Controllers;

/// <summary>
/// The devices of the current profile: every open instance of a client registers as a device over the real-time
/// connection of the devices (asyncapi.yaml). Devices can be renamed, and closed devices forgotten. Every device shows
/// the theme of the profile or a theme of its own (theme of a device).
/// </summary>
[ApiController]
[Authorize]
[ApiKeyPermission(ApiKeyPermission.ControlPlayback)]
[Route("api/v1/me/devices")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
public sealed class MyDevicesController(IDeviceService devices, IDeviceThemeService themes) : ControllerBase
{
    // Route constraint of a device id; other ids answer 404 like an unknown device.
    private const string DeviceIdRoute = "{deviceId:regex(^[[A-Za-z0-9._:-]]{{1,64}}$)}";

    /// <summary>
    /// Lists the devices of the current profile: open devices first, then the most recently active. A profile keeps
    /// at most 50 devices; opening another one forgets the least recently active closed devices above the limit.
    /// </summary>
    /// <param name="offset">Number of devices to skip.</param>
    /// <param name="limit">Maximum number of devices of the page.</param>
    /// <param name="ownTheme">Only the devices with (true) or without (false) a theme of their own; all devices if
    /// missing.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of devices.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet(Name = "ListMyDevices")]
    [ProducesResponseType<PageDto<DeviceDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<DeviceDto>>> ListMyDevicesAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        [FromQuery] bool? ownTheme = null,
        CancellationToken cancellationToken = default)
    {
        Page<DeviceView> page = await devices.ListAsync(User.GetUserId(), offset, limit, ownTheme, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return Ok(page.ToDto(device => device.ToDto()));
    }

    /// <summary>
    /// Renames a device of the current profile. The open devices of the profile learn the new name at once.
    /// </summary>
    /// <param name="deviceId">Id of the device.</param>
    /// <param name="request">The new name.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The device with its name.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>): a <c>name</c> that is empty after
    /// removing the spaces at its ends (<c>required</c>), longer than 100 characters (<c>max_length</c>) or with
    /// control characters (<c>invalid_format</c>).</response>
    /// <response code="404">The current profile has no device with this id (code <c>device.not_found</c>).</response>
    [HttpPatch(DeviceIdRoute, Name = "UpdateMyDevice")]
    [Consumes("application/json")]
    [ProducesResponseType<DeviceDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<DeviceDto>> UpdateMyDeviceAsync(
        string deviceId,
        UpdateDeviceDto request,
        CancellationToken cancellationToken)
    {
        Guid userId = User.GetUserId();
        if (request.Name is null)
        {
            DeviceView? device = await devices.GetAsync(userId, deviceId, cancellationToken);
            return device is null ? NotFoundProblem() : Ok(device.ToDto());
        }

        DeviceRenameResult result = await devices.RenameAsync(userId, deviceId, request.Name, cancellationToken);
        switch (result.Status)
        {
            case DeviceRenameStatus.Renamed:
                return Ok(result.Device!.ToDto());
            case DeviceRenameStatus.NotFound:
                return NotFoundProblem();
            case DeviceRenameStatus.Invalid:
                ModelState.AddValidationError(
                    "name",
                    result.Error!.Code.ToDto(),
                    (int?)result.Error.Min,
                    (int?)result.Error.Max);
                return ValidationProblem();
            default:
                throw new InvalidOperationException($"Unknown status {result.Status}.");
        }
    }

    /// <summary>
    /// Forgets a closed device of the current profile. It appears again when it opens WaveMP again.
    /// </summary>
    /// <param name="deviceId">Id of the device.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The device is forgotten.</response>
    /// <response code="404">The current profile has no device with this id (code <c>device.not_found</c>).</response>
    /// <response code="409">The device is open right now (code <c>device.online</c>).</response>
    [HttpDelete(DeviceIdRoute, Name = "DeleteMyDevice")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> DeleteMyDeviceAsync(string deviceId, CancellationToken cancellationToken)
    {
        DeviceDeleteStatus status = await devices.DeleteAsync(User.GetUserId(), deviceId, cancellationToken);
        return status switch
        {
            DeviceDeleteStatus.Deleted => NoContent(),
            DeviceDeleteStatus.NotFound => NotFoundProblem(),
            DeviceDeleteStatus.Online => this.Problem(ProblemCodeDto.DeviceOnline, StatusCodes.Status409Conflict),
            _ => throw new InvalidOperationException($"Unknown status {status}."),
        };
    }

    /// <summary>
    /// Reads the theme a device of the current profile shows: its own theme, otherwise the theme of the profile. A
    /// device the profile does not know yet (it has not opened the real-time connection) shows the theme of the
    /// profile. Clients read the theme of the device they run on at start and show it.
    /// </summary>
    /// <param name="deviceId">Id of the device.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The theme of the device.</response>
    /// <response code="404">The current profile does not exist any more (code <c>user.not_found</c>).</response>
    [HttpGet(DeviceIdRoute + "/theme", Name = "GetMyDeviceTheme")]
    [ProducesResponseType<DeviceThemeDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<DeviceThemeDto>> GetMyDeviceThemeAsync(
        string deviceId,
        CancellationToken cancellationToken)
    {
        DeviceThemeView? theme = await themes.GetAsync(User.GetUserId(), deviceId, cancellationToken);
        if (theme is null)
        {
            return this.Problem(ProblemCodeDto.UserNotFound, StatusCodes.Status404NotFound);
        }

        Response.Headers.CacheControl = "no-store";
        return Ok(theme.ToDto());
    }

    /// <summary>
    /// Chooses the theme of a device of the current profile: with the scope Device the device shows a theme of its
    /// own (also an uploaded theme) and other devices keep theirs; with the scope Profile it shows the theme of the
    /// profile again. The open devices of the profile learn it at once. If the own theme of a device is deleted, the
    /// device shows the theme of the profile again.
    /// </summary>
    /// <param name="deviceId">Id of the device.</param>
    /// <param name="request">The choice.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The theme the device shows now.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>): no <c>scope</c> (<c>required</c>),
    /// or with the scope Device no <c>id</c> or <c>appearance</c> (<c>required</c>), an <c>id</c> longer than 64
    /// characters (<c>max_length</c>) or of another form (<c>invalid_format</c>).</response>
    /// <response code="404">The current profile has no device with this id (code <c>device.not_found</c>); a device
    /// is known once it opened the real-time connection.</response>
    [HttpPut(DeviceIdRoute + "/theme", Name = "SetMyDeviceTheme")]
    [Consumes("application/json")]
    [ProducesResponseType<DeviceThemeDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<DeviceThemeDto>> SetMyDeviceThemeAsync(
        string deviceId,
        SetDeviceThemeDto request,
        CancellationToken cancellationToken)
    {
        DeviceThemeResult result = await themes.SetAsync(
            User.GetUserId(),
            deviceId,
            request.ToCommand(),
            cancellationToken);
        switch (result.Status)
        {
            case DeviceThemeStatus.Saved:
                return Ok(result.Theme!.ToDto());
            case DeviceThemeStatus.NotFound:
                return NotFoundProblem();
            case DeviceThemeStatus.Invalid:
                foreach (DeviceValidationError error in result.Errors)
                {
                    ModelState.AddValidationError(
                        error.Field,
                        error.Code.ToDto(),
                        (int?)error.Min,
                        (int?)error.Max);
                }

                return ValidationProblem();
            default:
                throw new InvalidOperationException($"Unknown status {result.Status}.");
        }
    }

    private ObjectResult NotFoundProblem()
    {
        return this.Problem(ProblemCodeDto.DeviceNotFound, StatusCodes.Status404NotFound);
    }
}
