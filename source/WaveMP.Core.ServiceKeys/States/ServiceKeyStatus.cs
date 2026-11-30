namespace WaveMP.Core.ServiceKeys.States;

/// <summary>
/// The state of the keys of a service as the settings show it.
/// </summary>
public enum ServiceKeyStatus
{
    /// <summary>
    /// No keys are set; the features that need them are off.
    /// </summary>
    NotSet,

    /// <summary>
    /// Keys are set but were not tested since they were saved (or since the start, for keys of the environment).
    /// </summary>
    NotTested,

    /// <summary>
    /// The last test of the keys succeeded.
    /// </summary>
    Working,

    /// <summary>
    /// The last test of the keys failed, or the stored keys cannot be read (see <see cref="ServiceKeyFailure"/>).
    /// </summary>
    Failed,
}
