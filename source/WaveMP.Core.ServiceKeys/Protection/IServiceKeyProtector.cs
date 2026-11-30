using WaveMP.Core.ServiceKeys.Values;

namespace WaveMP.Core.ServiceKeys.Protection;

/// <summary>
/// Encrypts the keys of the services before they are stored, with ASP.NET Core Data Protection (keys in the folder
/// <c>keys</c> of the data folder). All values of a service are one encrypted document.
/// </summary>
public interface IServiceKeyProtector
{
    string Protect(ServiceKeyValues values);

    /// <summary>
    /// The values, or <c>null</c> if they cannot be decrypted (e.g. the keys of the data folder were lost) or read.
    /// </summary>
    ServiceKeyValues? Unprotect(string protectedValues);
}
