using WaveMP.Core.Radio.Selections;

namespace WaveMP.Core.Radio.Tests.Selections;

internal static class RadioPickTestExtensions
{
    /// <summary>
    /// The ids of the chosen songs in their order, without their reasons.
    /// </summary>
    public static async Task<IReadOnlyList<Guid>> IdsAsync(this Task<IReadOnlyList<RadioPick>> picks)
    {
        return [.. (await picks).Select(pick => pick.TrackId)];
    }
}
