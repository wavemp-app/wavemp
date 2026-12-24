using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

/// <summary>
/// Access to the personal presets of the playlist import. Nothing is tracked.
/// </summary>
public interface IPlaylistImportPresetRepository
{
    /// <summary>
    /// Adds a preset, unless the user already has <paramref name="maxPresetsPerUser"/> presets; returns <c>false</c>
    /// then and adds nothing. A deletion of the user at the same time waits until the preset is saved and then removes
    /// it as well.
    /// </summary>
    /// <exception cref="UserNotFoundException">The user of the preset does not exist.</exception>
    Task<bool> AddAsync(
        PlaylistImportPreset preset,
        int maxPresetsPerUser,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// All presets of the user by name, then the oldest first.
    /// </summary>
    Task<IReadOnlyList<PlaylistImportPreset>> ListAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The preset of the user with the id; <c>null</c> if the user has none.
    /// </summary>
    Task<PlaylistImportPreset?> FindAsync(Guid id, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the preset of the user; <c>false</c> if the user has none with the id.
    /// </summary>
    Task<bool> DeleteAsync(Guid id, Guid userId, CancellationToken cancellationToken = default);
}
