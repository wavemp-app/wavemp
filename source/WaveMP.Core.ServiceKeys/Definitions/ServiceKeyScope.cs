namespace WaveMP.Core.ServiceKeys.Definitions;

/// <summary>
/// Who the keys of a service belong to.
/// </summary>
public enum ServiceKeyScope
{
    /// <summary>
    /// The whole server; only admins see and change them.
    /// </summary>
    Server,

    /// <summary>
    /// One profile each; every profile only sees and changes its own.
    /// </summary>
    Profile,
}
