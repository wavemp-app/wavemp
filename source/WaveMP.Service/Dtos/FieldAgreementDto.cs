using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Whether one value of two songs agrees, as the server compares it.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<FieldAgreementDto>))]
public enum FieldAgreementDto
{
    /// <summary>
    /// One of the two does not know the value.
    /// </summary>
    Unknown,

    /// <summary>
    /// Both know the value and it agrees.
    /// </summary>
    Same,

    /// <summary>
    /// Both know the value and it differs.
    /// </summary>
    Different,
}
