namespace WaveMP.Core.Radio.Selections;

/// <summary>
/// Chooses the next songs of a radio.
/// </summary>
public interface IRadioSelector
{
    /// <summary>
    /// At most <see cref="RadioRequest.Count"/> songs in the order they play, each with why it was chosen; empty if
    /// the library has no matching song. The seed of the station must exist.
    /// </summary>
    Task<IReadOnlyList<RadioPick>> SelectAsync(RadioRequest request, CancellationToken cancellationToken = default);
}
