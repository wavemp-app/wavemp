namespace WaveMP.Service.Tokens;

/// <summary>
/// Claims of the session token and of the authenticated principal.
/// </summary>
public static class WaveMpClaimTypes
{
    /// <summary>
    /// Id of the profile (user) the session belongs to.
    /// </summary>
    public const string Subject = "sub";

    /// <summary>
    /// Id of the session.
    /// </summary>
    public const string SessionId = "sid";

    /// <summary>
    /// Unique id of a ticket of the real-time connection of the devices.
    /// </summary>
    public const string TokenId = "jti";

    /// <summary>
    /// Role of the profile. Not part of the token: it is read from the database on every request, so a changed role
    /// applies at once.
    /// </summary>
    public const string Role = "role";

    /// <summary>
    /// A permission of the profile beyond its role, by its name (e.g. <c>ImportFiles</c>), one claim each. Not part of
    /// the token: read from the database on every request like the role.
    /// </summary>
    public const string Permission = "wmp_permission";
}
