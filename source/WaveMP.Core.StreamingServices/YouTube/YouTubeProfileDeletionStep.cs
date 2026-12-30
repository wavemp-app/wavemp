using WaveMP.Core.Users.Users;

namespace WaveMP.Core.StreamingServices.YouTube;

/// <summary>
/// Disconnects the Google account of a profile before the profile is deleted, so its access is revoked at Google as
/// with a disconnect in the settings; the removal of the connection by cascade alone would leave the access listed in
/// the Google account of the user.
/// </summary>
internal sealed class YouTubeProfileDeletionStep(IYouTubeConnectionService youTube) : IProfileDeletionStep
{
    public Task BeforeDeleteAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return youTube.DisconnectAsync(userId, cancellationToken);
    }
}
