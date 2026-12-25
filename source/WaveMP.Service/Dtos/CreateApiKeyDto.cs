using System.ComponentModel.DataAnnotations;
using WaveMP.Core.Users.ApiKeys;
using WaveMP.Data.Entities;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Creates a personal API key for the current profile.
/// </summary>
public sealed class CreateApiKeyDto
{
    /// <summary>
    /// Name of the key, e.g. the tool that uses it: 1 to 100 characters without control characters; spaces at the
    /// ends are removed.
    /// </summary>
    [Required]
    [StringLength(ApiKey.NameMaxLength, MinimumLength = 1)]
    public required string Name { get; init; }

    /// <summary>
    /// What the key allows: at least one permission the profile may grant (see ListMyApiKeyPermissions), each at most
    /// once.
    /// </summary>
    [Required]
    [MinLength(1)]
    [MaxLength(ApiKeyLimits.MaxPermissions)]
    public required IReadOnlyList<ApiKeyPermissionDto> Permissions { get; init; }
}
