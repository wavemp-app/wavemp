namespace WaveMP.Core.Collection.Dislikes;

/// <summary>
/// Outcome of giving or taking back a thumbs down.
/// </summary>
public enum DislikeStatus
{
    Done,

    /// <summary>
    /// The song does not exist.
    /// </summary>
    NotFound,
}
