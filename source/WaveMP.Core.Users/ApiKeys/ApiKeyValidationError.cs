namespace WaveMP.Core.Users.ApiKeys;

/// <summary>
/// A rejected field of a new API key.
/// </summary>
/// <param name="Field">The field, <c>name</c> or <c>permissions</c>.</param>
/// <param name="Code">Why it was rejected.</param>
/// <param name="Min">The lower limit the code refers to, where it has one.</param>
/// <param name="Max">The upper limit the code refers to, where it has one.</param>
public sealed record ApiKeyValidationError(
    string Field,
    ApiKeyValidationCode Code,
    int? Min = null,
    int? Max = null);
