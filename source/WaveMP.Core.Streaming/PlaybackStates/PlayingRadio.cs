namespace WaveMP.Core.Streaming.PlaybackStates;

/// <summary>
/// A radio that plays, with the name of what it starts from.
/// </summary>
/// <param name="Station">The radio.</param>
/// <param name="Name">The name of the genre, mood or artist, or the title of the album or track, as shown;
/// <c>null</c> for the personal radio and for a radio whose seed left the library.</param>
public sealed record PlayingRadio(PlaybackRadio Station, string? Name);
