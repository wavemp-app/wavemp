using System.Diagnostics.CodeAnalysis;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Users.Users;

/// <summary>
/// Result of creating or changing a user: the saved user or the reason why nothing was saved, and whether the change
/// changed what the profile may do (its role or the import of files), e.g. so its open connections reconnect with the
/// new rights.
/// </summary>
public sealed record UserResult(User? User, UserError? Error, bool AccessChanged = false)
{
    [MemberNotNullWhen(true, nameof(User))]
    public bool IsSuccess => User is not null;

    public static UserResult Success(User user, bool accessChanged = false)
    {
        return new UserResult(user, null, accessChanged);
    }

    public static UserResult Failure(UserError error)
    {
        return new UserResult(null, error);
    }
}
