namespace WaveMP.Core.Imports.Services;

/// <summary>
/// The profile that asks for imports: admins see all imports, other profiles their own.
/// </summary>
/// <param name="UserId">Id of the profile.</param>
/// <param name="IsAdmin">Whether the profile is an admin.</param>
public sealed record ImportViewer(Guid UserId, bool IsAdmin)
{
    public bool CanSee(Data.Entities.ImportItem item)
    {
        return IsAdmin || item.UserId == UserId;
    }
}
