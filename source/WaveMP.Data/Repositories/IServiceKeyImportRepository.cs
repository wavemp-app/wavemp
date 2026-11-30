namespace WaveMP.Data.Repositories;

/// <summary>
/// Moves keys that earlier versions of WaveMP kept in plain text in the server settings (see
/// <see cref="LegacyServiceKey"/>) to the encrypted keys of the services. Runs on every start, so a key that comes back
/// with a restored export of the database is moved as well; without such a key it changes nothing.
/// </summary>
public interface IServiceKeyImportRepository
{
    /// <summary>
    /// Moves the key in one transaction: the encrypted key is stored and the property is removed from the settings
    /// together, or nothing changes (e.g. when the start is interrupted), so the key is never lost and the next start
    /// tries again. If keys of the service are stored already, the newer of the two wins (by the time of their last
    /// change). Every other value of the settings stays as it is.
    /// </summary>
    /// <param name="legacy">Where the key was kept.</param>
    /// <param name="protect">Encrypts the key (the value of the property, trimmed) into the stored values.</param>
    /// <param name="now">The time of the change of the settings.</param>
    /// <param name="cancellationToken">Aborts the import; nothing changes then.</param>
    Task<LegacyServiceKeyImportStatus> ImportAsync(
        LegacyServiceKey legacy,
        Func<string, string> protect,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);
}
