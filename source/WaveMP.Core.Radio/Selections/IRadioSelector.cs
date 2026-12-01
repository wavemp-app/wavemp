namespace WaveMP.Core.Radio.Selections;

/// <summary>
/// Chooses the next songs of a radio.
/// </summary>
public interface IRadioSelector
{
    /// <summary>
    /// The ids of at most <see cref="RadioRequest.Count"/> songs in the order they play; empty if the library has no
    /// matching song. The seed of the station must exist.
    /// </summary>
    Task<IReadOnlyList<Guid>> SelectAsync(RadioRequest request, CancellationToken cancellationToken = default);
}
