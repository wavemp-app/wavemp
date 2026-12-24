using WaveMP.Data.Entities;

namespace WaveMP.Core.CdRips.Services;

/// <summary>
/// The profile that asks for rips: admins see all rips, other profiles their own.
/// </summary>
/// <param name="UserId">Id of the profile.</param>
/// <param name="IsAdmin">Whether the profile is an admin.</param>
public sealed record CdRipViewer(Guid UserId, bool IsAdmin)
{
    public bool CanSee(CdRip rip)
    {
        return IsAdmin || rip.UserId == UserId;
    }
}
