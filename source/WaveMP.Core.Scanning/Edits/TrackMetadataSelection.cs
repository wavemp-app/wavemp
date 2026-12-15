using WaveMP.Core.Metadata.Artists;

namespace WaveMP.Core.Scanning.Edits;

/// <summary>
/// A field of several tracks: the value they all have, or that their values differ.
/// </summary>
/// <param name="IsShared">Whether all tracks have the same value (also when none has a value).</param>
/// <param name="Value">The value of all tracks; <c>null</c> if they differ or none has a value.</param>
public sealed record SharedMetadataValue<T>(bool IsShared, T? Value)
{
    public static SharedMetadataValue<T> Different { get; } = new(false, default);
}

/// <summary>
/// The fields of a selection of tracks that the metadata editor of several tracks offers, each with the value all
/// tracks share or as different. Texts are compared as the scan stores them (see
/// <see cref="Metadata.Texts.MetadataText.Normalize"/>), artists by name and role in their order.
/// </summary>
public sealed record TrackMetadataSelection(
    SharedMetadataValue<IReadOnlyList<ArtistName>> Artists,
    SharedMetadataValue<string> Album,
    SharedMetadataValue<IReadOnlyList<string>> AlbumArtists,
    SharedMetadataValue<int?> Year,
    SharedMetadataValue<int?> DiscNumber,
    SharedMetadataValue<string> Genre,
    SharedMetadataValue<string> Mood);
