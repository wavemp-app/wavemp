namespace WaveMP.Core.StreamingServices.YouTube.Models;

/// <summary>
/// The data of a video that a song is derived from (see <see cref="YouTubeSongs"/>). Only metadata; nothing of the
/// video or its audio is read.
/// </summary>
/// <param name="Id">The video ID.</param>
/// <param name="Title">The title of the video.</param>
/// <param name="ChannelTitle">The name of its channel, e.g. <c>Artist - Topic</c> for the songs YouTube Music
/// publishes.</param>
/// <param name="Description">Its description.</param>
/// <param name="Duration">Its length; <c>null</c> if YouTube names none (e.g. a live stream).</param>
/// <param name="CategoryId">The id of its category; <c>10</c> is Music.</param>
public sealed record YouTubeVideo(
    string Id,
    string Title,
    string? ChannelTitle,
    string? Description,
    TimeSpan? Duration,
    string? CategoryId)
{
    /// <summary>
    /// The id of the category Music of YouTube.
    /// </summary>
    public const string MusicCategoryId = "10";

    public bool IsMusic => CategoryId == MusicCategoryId;
}
