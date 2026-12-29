using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.Sources;
using WaveMP.Core.ServiceKeys.States;
using WaveMP.Data.Entities;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class ServiceKeyMappingExtensions
{
    /// <summary>
    /// The state for the API: which values are set, never the values.
    /// </summary>
    public static ServiceKeyDto ToDto(this ServiceKeyState state)
    {
        return new ServiceKeyDto
        {
            Service = state.Definition.Service.ToDto(),
            Status = state.Status switch
            {
                ServiceKeyStatus.NotSet => ServiceKeyStatusDto.NotSet,
                ServiceKeyStatus.NotTested => ServiceKeyStatusDto.NotTested,
                ServiceKeyStatus.Working => ServiceKeyStatusDto.Working,
                ServiceKeyStatus.Failed => ServiceKeyStatusDto.Failed,
                _ => throw new ArgumentOutOfRangeException(nameof(state), state.Status, "Unknown status."),
            },
            Failure = state.Failure switch
            {
                null => null,
                ServiceKeyFailure.Rejected => ServiceKeyFailureDto.Rejected,
                ServiceKeyFailure.Unavailable => ServiceKeyFailureDto.Unavailable,
                ServiceKeyFailure.Unreadable => ServiceKeyFailureDto.Unreadable,
                _ => throw new ArgumentOutOfRangeException(nameof(state), state.Failure, "Unknown failure."),
            },
            Source = state.Source switch
            {
                ServiceKeySource.None => ServiceKeySourceDto.None,
                ServiceKeySource.Settings => ServiceKeySourceDto.Settings,
                ServiceKeySource.Environment => ServiceKeySourceDto.Environment,
                _ => throw new ArgumentOutOfRangeException(nameof(state), state.Source, "Unknown source."),
            },
            Fields = [.. state.Definition.Fields.Select(field => new ServiceKeyFieldStateDto
            {
                Field = field.Field.ToDto(),
                IsSet = state.SetFields.Contains(field.Field),
                MaxLength = field.MaxLength,
                EnvironmentVariable = field.EnvironmentVariable,
            })],
            TestedAt = state.TestedAt,
            UpdatedAt = state.UpdatedAt,
        };
    }

    public static ServiceKeysDto ToDto(this IReadOnlyList<ServiceKeyState> states)
    {
        return new ServiceKeysDto { Services = [.. states.Select(state => state.ToDto())] };
    }

    public static ExternalServiceDto ToDto(this ExternalService service)
    {
        return service switch
        {
            ExternalService.LastFm => ExternalServiceDto.LastFm,
            ExternalService.FanartTv => ExternalServiceDto.FanartTv,
            ExternalService.Spotify => ExternalServiceDto.Spotify,
            ExternalService.AppleMusic => ExternalServiceDto.AppleMusic,
            ExternalService.YouTube => ExternalServiceDto.YouTube,
            ExternalService.AcoustId => ExternalServiceDto.AcoustId,
            ExternalService.Discogs => ExternalServiceDto.Discogs,
            _ => throw new ArgumentOutOfRangeException(nameof(service), service, "Unknown service."),
        };
    }

    public static ExternalService ToEntity(this ExternalServiceDto service)
    {
        return service switch
        {
            ExternalServiceDto.LastFm => ExternalService.LastFm,
            ExternalServiceDto.FanartTv => ExternalService.FanartTv,
            ExternalServiceDto.Spotify => ExternalService.Spotify,
            ExternalServiceDto.AppleMusic => ExternalService.AppleMusic,
            ExternalServiceDto.YouTube => ExternalService.YouTube,
            ExternalServiceDto.AcoustId => ExternalService.AcoustId,
            ExternalServiceDto.Discogs => ExternalService.Discogs,
            _ => throw new ArgumentOutOfRangeException(nameof(service), service, "Unknown service."),
        };
    }

    public static ServiceKeyFieldDto ToDto(this ServiceKeyField field)
    {
        return field switch
        {
            ServiceKeyField.ApiKey => ServiceKeyFieldDto.ApiKey,
            ServiceKeyField.SharedSecret => ServiceKeyFieldDto.SharedSecret,
            ServiceKeyField.ClientId => ServiceKeyFieldDto.ClientId,
            ServiceKeyField.ClientSecret => ServiceKeyFieldDto.ClientSecret,
            ServiceKeyField.TeamId => ServiceKeyFieldDto.TeamId,
            ServiceKeyField.KeyId => ServiceKeyFieldDto.KeyId,
            ServiceKeyField.PrivateKey => ServiceKeyFieldDto.PrivateKey,
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown field."),
        };
    }

    /// <summary>
    /// The JSON name of the field in <see cref="SaveServiceKeyDto"/>, the key of its validation errors.
    /// </summary>
    public static string ToJsonName(this ServiceKeyField field)
    {
        return field switch
        {
            ServiceKeyField.ApiKey => "apiKey",
            ServiceKeyField.SharedSecret => "sharedSecret",
            ServiceKeyField.ClientId => "clientId",
            ServiceKeyField.ClientSecret => "clientSecret",
            ServiceKeyField.TeamId => "teamId",
            ServiceKeyField.KeyId => "keyId",
            ServiceKeyField.PrivateKey => "privateKey",
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown field."),
        };
    }

    public static ValidationErrorCodeDto ToCode(this ServiceKeyErrorReason reason)
    {
        return reason switch
        {
            ServiceKeyErrorReason.Required => ValidationErrorCodeDto.Required,
            ServiceKeyErrorReason.InvalidFormat => ValidationErrorCodeDto.InvalidFormat,
            ServiceKeyErrorReason.TooLong => ValidationErrorCodeDto.MaxLength,
            ServiceKeyErrorReason.UnknownField => ValidationErrorCodeDto.InvalidValue,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unknown reason."),
        };
    }

    /// <summary>
    /// The values of the request; fields that are not sent are left out and keep their stored value.
    /// </summary>
    public static IReadOnlyDictionary<ServiceKeyField, string?> ToValues(this SaveServiceKeyDto request)
    {
        Dictionary<ServiceKeyField, string?> values = [];
        Add(values, ServiceKeyField.ApiKey, request.ApiKey);
        Add(values, ServiceKeyField.SharedSecret, request.SharedSecret);
        Add(values, ServiceKeyField.ClientId, request.ClientId);
        Add(values, ServiceKeyField.ClientSecret, request.ClientSecret);
        Add(values, ServiceKeyField.TeamId, request.TeamId);
        Add(values, ServiceKeyField.KeyId, request.KeyId);
        Add(values, ServiceKeyField.PrivateKey, request.PrivateKey);
        return values;
    }

    private static void Add(Dictionary<ServiceKeyField, string?> values, ServiceKeyField field, string? value)
    {
        if (value is not null)
        {
            values[field] = value;
        }
    }
}
