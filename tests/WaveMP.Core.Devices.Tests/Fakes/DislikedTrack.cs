namespace WaveMP.Core.Devices.Tests.Fakes;

/// <summary>
/// The message that the profile gave a song the thumbs down, as <see cref="RecordingNotifier"/> records it.
/// </summary>
internal sealed record DislikedTrack(Guid TrackId);
