using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Sources;

namespace WaveMP.Core.ServiceKeys.States;

/// <summary>
/// The state of the keys of a service, without the values.
/// </summary>
/// <param name="Definition">The service.</param>
/// <param name="Source">Where the keys come from.</param>
/// <param name="SetFields">The fields that have a value.</param>
/// <param name="Status">The state.</param>
/// <param name="Failure">Why the keys failed; only with <see cref="ServiceKeyStatus.Failed"/>.</param>
/// <param name="TestedAt">When the keys were tested the last time; <c>null</c> while they were not tested.</param>
/// <param name="UpdatedAt">When the keys were saved; <c>null</c> for keys of the environment or without keys.</param>
public sealed record ServiceKeyState(
    ServiceKeyDefinition Definition,
    ServiceKeySource Source,
    IReadOnlySet<ServiceKeyField> SetFields,
    ServiceKeyStatus Status,
    ServiceKeyFailure? Failure,
    DateTimeOffset? TestedAt,
    DateTimeOffset? UpdatedAt);
