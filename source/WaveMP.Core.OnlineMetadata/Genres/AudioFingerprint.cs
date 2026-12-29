namespace WaveMP.Core.OnlineMetadata.Genres;

/// <summary>
/// The fingerprint of the sound of an audio file, as AcoustID expects it.
/// </summary>
/// <param name="Fingerprint">The compressed fingerprint of Chromaprint as base64 text.</param>
/// <param name="Duration">The duration of the whole file.</param>
public sealed record AudioFingerprint(string Fingerprint, TimeSpan Duration);
