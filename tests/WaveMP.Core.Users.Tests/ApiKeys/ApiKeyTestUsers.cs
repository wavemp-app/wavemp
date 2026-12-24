using WaveMP.Data.Entities;

namespace WaveMP.Core.Users.Tests.ApiKeys;

/// <summary>
/// Profiles of the tests of the API keys.
/// </summary>
internal static class ApiKeyTestUsers
{
    public static User Admin()
    {
        return Create("Admin", UserRole.Admin, canImportFiles: false);
    }

    public static User Listener(bool canImportFiles = false)
    {
        return Create("Listener", UserRole.User, canImportFiles);
    }

    private static User Create(string name, UserRole role, bool canImportFiles)
    {
        return new User
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            NormalizedName = name.ToUpperInvariant(),
            Initials = name[..1],
            Color = "#123456",
            Role = role,
            IsBuiltIn = false,
            CanImportFiles = canImportFiles,
            CreatedAt = DateTimeOffset.UnixEpoch,
        };
    }
}
