namespace WaveMP.Data.Repositories;

/// <summary>
/// What the import of a key from the server settings did.
/// </summary>
public enum LegacyServiceKeyImportStatus
{
    /// <summary>
    /// The settings hold no such key (any more); nothing changed.
    /// </summary>
    NothingToImport,

    /// <summary>
    /// The settings cannot be read as a JSON object; nothing changed, the settings stay as they are.
    /// </summary>
    Unreadable,

    /// <summary>
    /// The property was empty; it was removed from the settings.
    /// </summary>
    EmptyRemoved,

    /// <summary>
    /// The key was stored encrypted and removed from the settings.
    /// </summary>
    Imported,

    /// <summary>
    /// The settings were changed after the stored keys of the service: their key replaced the stored one and was
    /// removed from the settings.
    /// </summary>
    ReplacedOlder,

    /// <summary>
    /// The stored keys of the service are newer than the settings: they stay, and the older key was removed from the
    /// settings.
    /// </summary>
    KeptNewer,
}
