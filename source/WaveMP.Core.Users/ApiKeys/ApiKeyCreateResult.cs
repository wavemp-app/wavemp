namespace WaveMP.Core.Users.ApiKeys;

/// <summary>
/// The result of creating a personal API key.
/// </summary>
/// <param name="Status">The outcome.</param>
/// <param name="Key">The created key, for <see cref="ApiKeyCreateStatus.Created"/>.</param>
/// <param name="Secret">The key itself, for <see cref="ApiKeyCreateStatus.Created"/>; shown this once and never
/// stored.</param>
/// <param name="Error">The rejected field, for <see cref="ApiKeyCreateStatus.Invalid"/>.</param>
public sealed record ApiKeyCreateResult(
    ApiKeyCreateStatus Status,
    ApiKeyView? Key = null,
    string? Secret = null,
    ApiKeyValidationError? Error = null)
{
    public static ApiKeyCreateResult Invalid(ApiKeyValidationError error)
    {
        return new ApiKeyCreateResult(ApiKeyCreateStatus.Invalid, Error: error);
    }
}
