namespace WaveMP.Core.StreamingServices.YouTube.Models;

/// <summary>
/// The YouTube channel of a connected Google account.
/// </summary>
/// <param name="Name">The name of the channel; empty for an account without a channel.</param>
/// <param name="LikesPlaylistId">The id of the playlist of its liked videos, which YouTube only names to its owner;
/// <c>null</c> if YouTube names none.</param>
/// <param name="ChannelId">The id of the channel; <c>null</c> for an account without a channel.</param>
public sealed record YouTubeAccount(string Name, string? LikesPlaylistId, string? ChannelId = null);
