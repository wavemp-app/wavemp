using WaveMP.Core.Playlists.Imports.Tables;
using WaveMP.Data.Queries;

namespace WaveMP.Core.Playlists.Imports.Presets;

/// <summary>
/// The presets of the playlist import a profile can use: the shipped ones (see <see cref="ShippedPresets"/>) and the
/// personal ones it saved.
/// </summary>
public interface IPlaylistImportPresetService
{
    /// <summary>
    /// One page of the presets: the shipped ones by name, then the personal ones by name.
    /// </summary>
    Task<Page<PlaylistImportPreset>> ListAsync(
        Guid userId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// All presets of the profile, shipped ones first.
    /// </summary>
    Task<IReadOnlyList<PlaylistImportPreset>> AllAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The shipped preset or the personal preset of the profile with the id; <c>null</c> if there is none.
    /// </summary>
    Task<PlaylistImportPreset?> GetAsync(Guid userId, string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves a personal preset: a name of 1 to 100 characters without control characters (after removing the spaces at
    /// its ends) and columns of which one fills the title. A profile has at most
    /// <see cref="Options.PlaylistOptions.MaxImportPresetsPerUser"/> presets.
    /// </summary>
    Task<PresetCreateResult> CreateAsync(
        Guid userId,
        string? name,
        bool json,
        TableDelimiter? delimiter,
        bool? hasHeader,
        IReadOnlyList<PresetColumn> columns,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a personal preset of the profile; <c>false</c> if it has none with the id.
    /// </summary>
    Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
}
