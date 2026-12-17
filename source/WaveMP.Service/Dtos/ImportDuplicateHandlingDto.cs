using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// What the import folder does with a file whose song is already in the library (a song with the same artist and title
/// and a similar duration that already has a file of the same kind).
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<ImportDuplicateHandlingDto>))]
public enum ImportDuplicateHandlingDto
{
    /// <summary>
    /// Imports the file and marks it as a possible duplicate; the review decides.
    /// </summary>
    Review,

    /// <summary>
    /// Does not import the file; it goes into the folder _failed of the import folder (code duplicate).
    /// </summary>
    Skip,
}
