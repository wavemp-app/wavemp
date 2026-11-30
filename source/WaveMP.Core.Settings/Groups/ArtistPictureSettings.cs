using System.Text.Json.Serialization;

namespace WaveMP.Core.Settings.Groups;

/// <summary>
/// Settings of the artist pictures from the internet: Wikidata and Wikimedia Commons (through the MusicBrainz artist)
/// and, with the API key of fanart.tv from the settings of services, fanart.tv. The online lookup is off by default;
/// while it is off, WaveMP sends no request for artist pictures to any service. Stored as the settings group
/// <see cref="Key"/>; values missing in the stored JSON keep the defaults below. The address of MusicBrainz and the
/// time between its requests come from <see cref="OnlineMetadataSettings"/>. Earlier versions kept the API key of
/// fanart.tv in this group; the start moves it to the settings of services.
/// </summary>
public sealed class ArtistPictureSettings
{
    /// <summary>
    /// Key of the settings group.
    /// </summary>
    public const string Key = "artist-pictures";

    /// <summary>
    /// Whether admins may look up artist pictures online. Off by default, because it sends artist names to MusicBrainz
    /// and MusicBrainz artist ids to Wikidata, Wikimedia Commons and fanart.tv.
    /// </summary>
    public bool OnlineLookupEnabled { get; init; }

    /// <summary>
    /// The API key of fanart.tv as earlier versions kept it in this group, in plain text. It is only carried along
    /// unchanged until the start moved it to the settings of services, so that saving the settings before never
    /// loses it; nothing else reads it.
    /// </summary>
    [JsonPropertyName("fanartTvApiKey")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyFanartTvApiKey { get; init; }
}
