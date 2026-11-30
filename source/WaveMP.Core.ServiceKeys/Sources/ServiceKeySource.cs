namespace WaveMP.Core.ServiceKeys.Sources;

/// <summary>
/// Where the keys of a service come from.
/// </summary>
public enum ServiceKeySource
{
    /// <summary>
    /// The service has no keys.
    /// </summary>
    None,

    /// <summary>
    /// The keys were entered in the settings of services.
    /// </summary>
    Settings,

    /// <summary>
    /// The keys come from environment variables; they replace the settings and cannot be changed in the app.
    /// </summary>
    Environment,
}
