using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Values;

namespace WaveMP.Core.ServiceKeys.Protection;

internal sealed class ServiceKeyProtector(IDataProtectionProvider provider) : IServiceKeyProtector
{
    /// <summary>
    /// Purpose of the protector; changing it makes all stored keys unreadable.
    /// </summary>
    public const string Purpose = "WaveMP.ServiceKeys.v1";

    private readonly IDataProtector _protector = provider.CreateProtector(Purpose);

    public string Protect(ServiceKeyValues values)
    {
        var document = values.ToDictionary()
            .ToDictionary(value => value.Key.ToString(), value => value.Value);
        return _protector.Protect(JsonSerializer.Serialize(document));
    }

    public ServiceKeyValues? Unprotect(string protectedValues)
    {
        string json;
        try
        {
            json = _protector.Unprotect(protectedValues);
        }
        catch (CryptographicException)
        {
            return null;
        }

        try
        {
            Dictionary<string, string>? document = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            if (document is null)
            {
                return null;
            }

            Dictionary<ServiceKeyField, string> values = [];
            foreach ((string name, string value) in document)
            {
                // A field this version does not know (written by a newer one) is left out.
                if (Enum.TryParse(name, ignoreCase: false, out ServiceKeyField field) && Enum.IsDefined(field))
                {
                    values[field] = value;
                }
            }

            return new ServiceKeyValues(values);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
