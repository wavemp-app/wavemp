using WaveMP.Core.Users.Permissions;
using WaveMP.Core.Users.Sessions;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class SessionMappingExtensions
{
    public static SessionDto ToDto(this ActiveSession session)
    {
        return new SessionDto
        {
            Id = session.Session.Id,
            Profile = session.User.ToProfileDto(),
            CreatedAt = session.Session.CreatedAt,
            ExpiresAt = session.Session.ExpiresAt,
            Permissions = [.. ProfilePermissions.Of(session.User).Select(ToDto)],
        };
    }

    public static PermissionDto ToDto(this ProfilePermission permission)
    {
        return permission switch
        {
            ProfilePermission.EditMetadata => PermissionDto.EditMetadata,
            ProfilePermission.ManageFiles => PermissionDto.ManageFiles,
            ProfilePermission.ManageOwnAlbums => PermissionDto.ManageOwnAlbums,
            ProfilePermission.ImportFiles => PermissionDto.ImportFiles,
            ProfilePermission.DeleteSongs => PermissionDto.DeleteSongs,
            ProfilePermission.MergeSongs => PermissionDto.MergeSongs,
            _ => throw new ArgumentOutOfRangeException(nameof(permission), permission, "Unknown permission."),
        };
    }
}
