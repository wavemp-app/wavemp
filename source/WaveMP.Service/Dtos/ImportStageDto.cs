using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The steps of the import pipeline, in their order.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<ImportStageDto>))]
public enum ImportStageDto
{
    /// <summary>
    /// Checks that the file is complete, can be read and is not protected.
    /// </summary>
    Checking,

    /// <summary>
    /// Reads the tags and places the file with the layout template.
    /// </summary>
    ReadingTags,

    /// <summary>
    /// Looks for a song of the library with the same artist, title and a similar duration.
    /// </summary>
    DetectingDuplicates,

    /// <summary>
    /// Moves the file into its media source.
    /// </summary>
    Moving,

    /// <summary>
    /// Adds the file to the library.
    /// </summary>
    AddingToLibrary,

    /// <summary>
    /// Looks up the metadata of the song in the online services.
    /// </summary>
    LookingUpMetadata,
}
