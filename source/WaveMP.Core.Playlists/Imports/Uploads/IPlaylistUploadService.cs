using WaveMP.Core.Playlists.Imports.Presets;

namespace WaveMP.Core.Playlists.Imports.Uploads;

/// <summary>
/// The general playlist import in steps: a profile uploads a file once; the server reads it and, for a table (CSV,
/// TSV, JSON), returns its columns with samples and a proposed mapping (by a preset that recognizes it, else by the
/// names of its columns). The profile changes the mapping and sees the first songs it gives, then previews the import
/// with the songs the library has, and imports the playlists it picked (<see cref="IPlaylistImportService"/>). A
/// fixed playlist format goes straight to the preview. The file is kept in memory for a while (see
/// <see cref="Options.PlaylistOptions.ImportUploadLifetime"/>).
/// </summary>
public interface IPlaylistUploadService
{
    /// <summary>
    /// Reads the file and keeps it, unless it is none of the formats, has no song or is too large.
    /// </summary>
    Task<PlaylistUploadResult> UploadAsync(
        Guid userId,
        byte[] content,
        string? fileName,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The upload of the profile with its format and, for a table, the proposed mapping; it is kept longer.
    /// <c>null</c> if the profile has no upload with the id.
    /// </summary>
    Task<PlaylistUploadResult?> GetAsync(Guid userId, Guid uploadId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the table of the upload with the mapping: its columns, the mapping as applied and its first songs.
    /// </summary>
    Task<PlaylistMappingResult> MapAsync(
        Guid userId,
        Guid uploadId,
        PlaylistMappingRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The playlists of the upload with what an import would do with each song; a table is read with the mapping.
    /// Status <see cref="PlaylistFileStatus.InvalidMapping"/> of the preview if the mapping cannot be imported.
    /// </summary>
    Task<PlaylistUploadPreviewResult> PreviewAsync(
        Guid userId,
        Guid uploadId,
        PlaylistMappingRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves the mapping of the table of the upload as a personal preset: the mapped columns by their names, or by
    /// their numbers for a table without header line, with its separator and header line.
    /// </summary>
    Task<PresetCreateResult> SavePresetAsync(
        Guid userId,
        Guid uploadId,
        string? name,
        PlaylistMappingRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the upload; <c>false</c> if the profile has none with the id.
    /// </summary>
    bool Remove(Guid userId, Guid uploadId);
}
