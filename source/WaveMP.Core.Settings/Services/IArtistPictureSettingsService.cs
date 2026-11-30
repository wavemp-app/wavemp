using WaveMP.Core.Settings.Groups;

namespace WaveMP.Core.Settings.Services;

/// <summary>
/// Reads and changes the settings of the artist pictures.
/// </summary>
public interface IArtistPictureSettingsService
{
    Task<ArtistPictureSettings> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves the changes. They apply at once: the snapshot is replaced and every
    /// <see cref="Handlers.ISettingsChangeHandler{T}"/> is told. Returns the saved settings.
    /// </summary>
    Task<ArtistPictureSettings> UpdateAsync(
        UpdateArtistPictureSettingsCommand command,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads the saved settings into the snapshot. Runs on start, after the migrations.
    /// </summary>
    Task InitializeAsync(CancellationToken cancellationToken = default);
}
