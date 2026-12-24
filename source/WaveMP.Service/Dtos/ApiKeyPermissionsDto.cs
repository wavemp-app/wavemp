namespace WaveMP.Service.Dtos;

/// <summary>
/// The permissions the current profile may grant its API keys.
/// </summary>
public sealed class ApiKeyPermissionsDto
{
    /// <summary>
    /// The permissions, in a fixed order: every profile may grant ReadLibrary, ControlPlayback and ManageCollection,
    /// profiles that may import files Upload, and admins Admin.
    /// </summary>
    public required IReadOnlyList<ApiKeyPermissionDto> Permissions { get; init; }
}
