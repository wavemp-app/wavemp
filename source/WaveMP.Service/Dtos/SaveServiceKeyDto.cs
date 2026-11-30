using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The keys of an external service. Surrounding white space is removed. A missing, null or empty value keeps the stored
/// one, since stored values are never returned; to remove the keys, use DeleteServiceKey. Write-only: responses only
/// say which values are set.
/// </summary>
public sealed class SaveServiceKeyDto
{
    /// <summary>
    /// The API key (all services): letters (A to Z) and digits, at most <c>maxLength</c> of the field.
    /// </summary>
    [StringLength(256)]
    public string? ApiKey { get; init; }

    /// <summary>
    /// The shared secret (Last.fm only): letters (A to Z) and digits, at most <c>maxLength</c> of the field.
    /// </summary>
    [StringLength(256)]
    public string? SharedSecret { get; init; }
}
