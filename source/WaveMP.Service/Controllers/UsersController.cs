using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Users.Pins;
using WaveMP.Core.Users.Users;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Dtos;
using WaveMP.Service.Extensions;
using WaveMP.Service.Hubs;
using WaveMP.Service.Mappings;
using WaveMP.Service.Queries;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.Controllers;

/// <summary>
/// Management of the users (profiles), for admins only.
/// </summary>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.Admin)]
[Route("api/v1/users")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
public sealed class UsersController(IUserService users, IPinService pins, DeviceHubSessionCloser deviceHub)
    : ControllerBase
{
    private const string GetUserRoute = "GetUser";

    /// <summary>
    /// Lists the users, sorted and optionally filtered by role.
    /// </summary>
    /// <param name="offset">Number of users to skip.</param>
    /// <param name="limit">Maximum number of users of the page.</param>
    /// <param name="sort">Sort key; ties are sorted by id.</param>
    /// <param name="direction">Sort direction.</param>
    /// <param name="role">Only users with this role.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">One page of users.</response>
    /// <response code="400">Invalid query parameters (code <c>request.invalid</c>).</response>
    [HttpGet(Name = "ListUsers")]
    [ProducesResponseType<PageDto<UserDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PageDto<UserDto>>> ListUsersAsync(
        [FromQuery, Range(0, int.MaxValue)] int offset = 0,
        [FromQuery, Range(1, PageLimits.MaxLimit)] int limit = PageLimits.DefaultLimit,
        [FromQuery] UserSortDto sort = UserSortDto.Name,
        [FromQuery] SortDirectionDto direction = SortDirectionDto.Asc,
        [FromQuery] RoleDto? role = null,
        CancellationToken cancellationToken = default)
    {
        // Model binding of query parameters also accepts numbers for enums, including undefined ones.
        if (!Enum.IsDefined(sort))
        {
            ModelState.AddValidationError(nameof(sort), ValidationErrorCodeDto.InvalidValue);
        }

        if (!Enum.IsDefined(direction))
        {
            ModelState.AddValidationError(nameof(direction), ValidationErrorCodeDto.InvalidValue);
        }

        if (role is { } value && !Enum.IsDefined(value))
        {
            ModelState.AddValidationError(nameof(role), ValidationErrorCodeDto.InvalidValue);
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem();
        }

        UserListQuery query = new(offset, limit, sort.ToEntity(), direction.ToEntity(), role?.ToEntity());
        Page<User> page = await users.ListAsync(query, cancellationToken);
        return Ok(page.ToDto(user => user.ToUserDto()));
    }

    /// <summary>
    /// Returns a user.
    /// </summary>
    /// <param name="id">Id of the user.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The user.</response>
    /// <response code="404">The user does not exist (code <c>user.not_found</c>).</response>
    [HttpGet("{id:guid}", Name = GetUserRoute)]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<UserDto>> GetUserAsync(Guid id, CancellationToken cancellationToken)
    {
        User? user = await users.GetAsync(id, cancellationToken);
        return user is null
            ? this.Problem(ProblemCodeDto.UserNotFound, StatusCodes.Status404NotFound)
            : Ok(user.ToUserDto());
    }

    /// <summary>
    /// Creates a user. Missing initials are derived from the name, a missing color is the least used one.
    /// </summary>
    /// <param name="request">The new user.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="201">The created user; Location points to it.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>).</response>
    /// <response code="409">The name is taken (code <c>user.name_taken</c>).</response>
    [NoApiKey]
    [HttpPost(Name = "CreateUser")]
    [Consumes("application/json")]
    [ProducesResponseType<UserDto>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<UserDto>> CreateUserAsync(
        CreateUserDto request,
        CancellationToken cancellationToken)
    {
        CreateUserCommand command = new(
            request.Name,
            request.Initials,
            request.Color,
            request.Role?.ToEntity(),
            request.CanImportFiles ?? false);
        UserResult result = await users.CreateAsync(command, cancellationToken);
        if (!result.IsSuccess)
        {
            return Failure(result.Error!.Value);
        }

        return CreatedAtRoute(GetUserRoute, new { id = result.User.Id }, result.User.ToUserDto());
    }

    /// <summary>
    /// Changes a user. Missing or null values stay unchanged. If its role or the import of files changes, the real-time
    /// connections of its devices are closed, so they connect again with the new rights.
    /// </summary>
    /// <param name="id">Id of the user.</param>
    /// <param name="request">The changes.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="200">The changed user.</response>
    /// <response code="400">The request is invalid (code <c>request.invalid</c>).</response>
    /// <response code="404">The user does not exist (code <c>user.not_found</c>).</response>
    /// <response code="409">Conflict (code <c>user.name_taken</c> or <c>user.built_in_admin</c>).</response>
    [NoApiKey]
    [HttpPatch("{id:guid}", Name = "UpdateUser")]
    [Consumes("application/json")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDto>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<UserDto>> UpdateUserAsync(
        Guid id,
        UpdateUserDto request,
        CancellationToken cancellationToken)
    {
        UpdateUserCommand command = new(
            request.Name,
            request.Initials,
            request.Color,
            request.Role?.ToEntity(),
            request.CanImportFiles);
        UserResult result = await users.UpdateAsync(id, command, cancellationToken);
        if (!result.IsSuccess)
        {
            return Failure(result.Error!.Value);
        }

        if (result.AccessChanged)
        {
            // Open connections keep the rights of the moment they connected, e.g. for the notices of the
            // administration; they reconnect with the new ones.
            await deviceHub.CloseUserAsync(id, cancellationToken);
        }

        return Ok(result.User.ToUserDto());
    }

    /// <summary>
    /// Deletes a user with its settings and sessions; the real-time connections of its devices are closed.
    /// </summary>
    /// <param name="id">Id of the user.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The user is deleted.</response>
    /// <response code="404">The user does not exist (code <c>user.not_found</c>).</response>
    /// <response code="409">The built-in admin profile cannot be deleted (code <c>user.built_in_admin</c>).</response>
    [NoApiKey]
    [HttpDelete("{id:guid}", Name = "DeleteUser")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> DeleteUserAsync(Guid id, CancellationToken cancellationToken)
    {
        UserError? error = await users.DeleteAsync(id, cancellationToken);
        if (error is { } value)
        {
            return Failure(value);
        }

        await deviceHub.CloseUserAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Resets the PIN of a profile, e.g. after it was forgotten: the profile can then be selected without a PIN, and a
    /// lockout after wrong PINs ends.
    /// </summary>
    /// <param name="id">Id of the user.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    /// <response code="204">The profile has no PIN (also if it had none before).</response>
    /// <response code="404">The user does not exist (code <c>user.not_found</c>).</response>
    /// <response code="409">The PIN of the built-in admin profile is set by ADMIN_PIN (code
    /// <c>pin.managed_by_environment</c>).</response>
    [NoApiKey]
    [HttpDelete("{id:guid}/pin", Name = "ResetUserPin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> ResetUserPinAsync(Guid id, CancellationToken cancellationToken)
    {
        PinChangeStatus status = await pins.RemoveAsync(id, cancellationToken);
        return status == PinChangeStatus.Success ? NoContent() : this.PinProblem(status);
    }

    private ActionResult Failure(UserError error)
    {
        return error switch
        {
            UserError.NotFound => this.Problem(ProblemCodeDto.UserNotFound, StatusCodes.Status404NotFound),
            UserError.NameTaken => this.Problem(ProblemCodeDto.UserNameTaken, StatusCodes.Status409Conflict),
            UserError.BuiltInAdmin => this.Problem(ProblemCodeDto.UserBuiltInAdmin, StatusCodes.Status409Conflict),
            UserError.InvalidName => Invalid("name", ValidationErrorCodeDto.InvalidValue),
            UserError.InvalidInitials => Invalid("initials", ValidationErrorCodeDto.InvalidValue),
            UserError.InvalidColor => Invalid("color", ValidationErrorCodeDto.InvalidFormat),
            _ => throw new ArgumentOutOfRangeException(nameof(error), error, "Unknown error."),
        };
    }

    private ActionResult Invalid(string field, ValidationErrorCodeDto code)
    {
        ModelState.AddValidationError(field, code);
        return ValidationProblem();
    }
}
