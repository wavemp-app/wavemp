using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Service.Dtos;
using WaveMP.Service.Mappings;

namespace WaveMP.Service.Extensions;

public static class ServiceKeyControllerExtensions
{
    /// <summary>
    /// The response to a change or test of the keys of a service, for the keys of the server and of the profile.
    /// </summary>
    public static ActionResult ServiceKeyResponse(this ControllerBase controller, ServiceKeyResult result)
    {
        switch (result.Status)
        {
            case ServiceKeyOperationStatus.Done when result.IsDone:
                return controller.Ok(result.State.ToDto());
            case ServiceKeyOperationStatus.SetByEnvironment:
                return controller.Problem(ProblemCodeDto.KeySetByEnvironment, StatusCodes.Status409Conflict);
            case ServiceKeyOperationStatus.NotSet:
                return controller.Problem(ProblemCodeDto.KeyNotSet, StatusCodes.Status409Conflict);
            case ServiceKeyOperationStatus.Invalid:
                foreach (ServiceKeyValidationError error in result.Errors)
                {
                    controller.ModelState.AddValidationError(
                        error.Field.ToJsonName(),
                        error.Reason.ToCode(),
                        max: error.MaxLength);
                }

                return controller.ValidationProblem();
            case ServiceKeyOperationStatus.UnknownService:
                // A service of the other owner: the keys of profiles are no keys of the server and the other way round.
                controller.ModelState.AddValidationError("service", ValidationErrorCodeDto.InvalidValue);
                return controller.ValidationProblem();
            default:
                throw new ArgumentOutOfRangeException(nameof(result), result.Status, "Unknown status.");
        }
    }
}
