using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// A value of the keys of a service. Its JSON name in SaveServiceKey and in validation errors is the camel case name
/// (<c>apiKey</c>, <c>sharedSecret</c>).
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<ServiceKeyFieldDto>))]
public enum ServiceKeyFieldDto
{
    ApiKey,
    SharedSecret,
}
