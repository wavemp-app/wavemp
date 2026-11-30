using System.Diagnostics.CodeAnalysis;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.States;

namespace WaveMP.Core.ServiceKeys.Services;

/// <summary>
/// Result of a change or test of the keys of a service.
/// </summary>
public enum ServiceKeyOperationStatus
{
    /// <summary>
    /// Done; the result carries the new state.
    /// </summary>
    Done,

    /// <summary>
    /// The service has no keys for this owner (e.g. keys of the server asked for by a profile).
    /// </summary>
    UnknownService,

    /// <summary>
    /// The keys come from environment variables and cannot be changed in the app.
    /// </summary>
    SetByEnvironment,

    /// <summary>
    /// No keys are set, so there is nothing to remove or test.
    /// </summary>
    NotSet,

    /// <summary>
    /// The values are invalid; nothing was saved (see <see cref="ServiceKeyResult.Errors"/>).
    /// </summary>
    Invalid,
}

/// <summary>
/// Why a value of the keys was rejected.
/// </summary>
public enum ServiceKeyErrorReason
{
    /// <summary>
    /// The field has no value, and none is stored.
    /// </summary>
    Required,

    /// <summary>
    /// The value contains other characters than allowed.
    /// </summary>
    InvalidFormat,

    /// <summary>
    /// The value is longer than allowed (see <see cref="ServiceKeyValidationError.MaxLength"/>).
    /// </summary>
    TooLong,

    /// <summary>
    /// The service has no such field.
    /// </summary>
    UnknownField,
}

/// <summary>
/// A rejected value of the keys.
/// </summary>
public sealed record ServiceKeyValidationError(
    ServiceKeyField Field,
    ServiceKeyErrorReason Reason,
    int? MaxLength = null);

/// <summary>
/// Result of a change or test of the keys of a service.
/// </summary>
/// <param name="Status">What happened.</param>
/// <param name="State">The state afterwards; set with <see cref="ServiceKeyOperationStatus.Done"/>.</param>
/// <param name="Errors">The rejected values with <see cref="ServiceKeyOperationStatus.Invalid"/>.</param>
public sealed record ServiceKeyResult(
    ServiceKeyOperationStatus Status,
    ServiceKeyState? State,
    IReadOnlyList<ServiceKeyValidationError> Errors)
{
    [MemberNotNullWhen(true, nameof(State))]
    public bool IsDone => Status == ServiceKeyOperationStatus.Done && State is not null;

    public static ServiceKeyResult Done(ServiceKeyState state)
    {
        return new ServiceKeyResult(ServiceKeyOperationStatus.Done, state, []);
    }

    public static ServiceKeyResult Failed(ServiceKeyOperationStatus status)
    {
        return new ServiceKeyResult(status, null, []);
    }

    public static ServiceKeyResult Invalid(IReadOnlyList<ServiceKeyValidationError> errors)
    {
        return new ServiceKeyResult(ServiceKeyOperationStatus.Invalid, null, errors);
    }
}
