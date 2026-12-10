using WaveMP.Data.Entities;

namespace WaveMP.Core.Recaps.Shares;

/// <summary>
/// A recap to share with the other profiles.
/// </summary>
/// <param name="UserId">The user who shares the recap.</param>
/// <param name="Period">How the period was chosen.</param>
/// <param name="From">First day of a custom period; <c>null</c> from the first play on. Every other period gets its
/// days from the server (see <see cref="Statistics.RecapPeriods"/>).</param>
/// <param name="To">Last day of a custom period; required for it.</param>
/// <param name="TimeZone">IANA time zone of the days.</param>
/// <param name="Design">Id of the design the recap is shown in.</param>
public sealed record RecapShareRequest(
    Guid UserId,
    RecapPeriod Period,
    DateOnly? From,
    DateOnly? To,
    string TimeZone,
    string Design);
