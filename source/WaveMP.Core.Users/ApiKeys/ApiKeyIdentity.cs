using WaveMP.Data.Entities;

namespace WaveMP.Core.Users.ApiKeys;

/// <summary>
/// The profile a request with a valid API key acts as.
/// </summary>
/// <param name="KeyId">Id of the key, the same as the id of its session.</param>
/// <param name="User">The profile of the key.</param>
/// <param name="Access">What the request may do (see <see cref="ProfileAccess.Of"/>).</param>
public sealed record ApiKeyIdentity(Guid KeyId, User User, ProfileAccess Access);
