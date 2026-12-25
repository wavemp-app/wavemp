using WaveMP.Data.Entities;

namespace WaveMP.Service.ApiKeys;

/// <summary>
/// Sets which permission of a personal API key an endpoint needs, instead of the one
/// <see cref="ApiKeyEndpoints.RequiredPermission"/> derives from it; on a controller or an action, the action wins.
/// See <see cref="ApiKeyPermissionAttribute"/> and <see cref="NoApiKeyAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public abstract class ApiKeyAccessAttribute : Attribute
{
    /// <summary>
    /// The permission the endpoint needs; <c>null</c> if it never accepts API keys.
    /// </summary>
    public abstract ApiKeyPermission? Permission { get; }
}

/// <summary>
/// The endpoint needs the permission of a personal API key, e.g. <see cref="ApiKeyPermission.ControlPlayback"/> for
/// the playback state.
/// </summary>
/// <param name="permission">The permission.</param>
public sealed class ApiKeyPermissionAttribute(ApiKeyPermission permission) : ApiKeyAccessAttribute
{
    public override ApiKeyPermission? Permission { get; } = permission;
}

/// <summary>
/// The endpoint never accepts personal API keys (403), e.g. the management of the keys and of the sessions: a key
/// cannot create another key or end itself through the session endpoints.
/// </summary>
public sealed class NoApiKeyAttribute : ApiKeyAccessAttribute
{
    public override ApiKeyPermission? Permission => null;
}

/// <summary>
/// Opens the endpoints of the library and the collection of the profile to personal API keys by their HTTP method:
/// GET and HEAD need <see cref="ApiKeyPermission.ReadLibrary"/>, the other methods
/// <see cref="ApiKeyPermission.ManageCollection"/>. An <see cref="ApiKeyAccessAttribute"/> and the policies of the
/// administration and the imports come first (see <see cref="ApiKeyEndpoints.RequiredPermission"/>); endpoints
/// without any of them never accept API keys.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public sealed class ApiKeyByMethodAttribute : Attribute;
