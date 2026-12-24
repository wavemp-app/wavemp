using Microsoft.Extensions.Options;
using WaveMP.Core.Playlists.Imports.Presets;
using WaveMP.Core.Playlists.Imports.Tables;
using WaveMP.Core.Playlists.Options;

namespace WaveMP.Core.Playlists.Imports.Uploads;

internal sealed class PlaylistUploadService(
    PlaylistUploadStore store,
    IPlaylistImportService imports,
    IPlaylistImportPresetService presets,
    IOptions<PlaylistOptions> options) : IPlaylistUploadService
{
    public async Task<PlaylistUploadResult> UploadAsync(
        Guid userId,
        byte[] content,
        string? fileName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        PlaylistOptions limits = options.Value;
        PlaylistFileContent? file = PlaylistFileReader.Open(content, fileName, TableOptions.Detect);
        if (file is null)
        {
            return new PlaylistUploadResult(PlaylistFileStatus.Unrecognized);
        }

        if (file.Table is not { } table)
        {
            PlaylistFileResult read = PlaylistFileReader.Limit(
                file.Format,
                file.Playlists ?? [],
                limits.MaxImportPlaylists,
                limits.MaxImportSongs);
            return read.Status == PlaylistFileStatus.Ok
                ? new PlaylistUploadResult(PlaylistFileStatus.Ok, store.Add(userId, content, fileName), file.Format)
                : new PlaylistUploadResult(read.Status);
        }

        if (table.Rows.Count == 0)
        {
            return new PlaylistUploadResult(PlaylistFileStatus.Empty);
        }

        if (table.Rows.Count > limits.MaxImportSongs)
        {
            return new PlaylistUploadResult(PlaylistFileStatus.TooLarge);
        }

        IReadOnlyList<PlaylistImportPreset> all = await presets.AllAsync(userId, cancellationToken);
        PlaylistMappingView view = View(file, table, null, null, all);
        return new PlaylistUploadResult(
            PlaylistFileStatus.Ok,
            store.Add(userId, content, fileName),
            file.Format,
            view);
    }

    public async Task<PlaylistUploadResult?> GetAsync(
        Guid userId,
        Guid uploadId,
        CancellationToken cancellationToken = default)
    {
        (PlaylistUploadStatus _, Prepared? prepared) = await PrepareAsync(
            userId,
            uploadId,
            PlaylistMappingRequest.Proposed,
            cancellationToken);
        if (prepared is null)
        {
            return null;
        }

        PlaylistMappingView? view = prepared.File.Table is { } table
            ? View(prepared.File, table, null, null, prepared.Presets)
            : null;
        return new PlaylistUploadResult(PlaylistFileStatus.Ok, prepared.Upload, prepared.File.Format, view);
    }

    public async Task<PlaylistMappingResult> MapAsync(
        Guid userId,
        Guid uploadId,
        PlaylistMappingRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        (PlaylistUploadStatus status, Prepared? prepared) = await PrepareAsync(
            userId,
            uploadId,
            request,
            cancellationToken);
        if (prepared is null)
        {
            return new PlaylistMappingResult(status);
        }

        if (prepared.File.Table is not { } table)
        {
            return new PlaylistMappingResult(PlaylistUploadStatus.NoTable);
        }

        return new PlaylistMappingResult(
            PlaylistUploadStatus.Ok,
            View(prepared.File, table, prepared.Preset, request.Columns, prepared.Presets));
    }

    public async Task<PlaylistUploadPreviewResult> PreviewAsync(
        Guid userId,
        Guid uploadId,
        PlaylistMappingRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        (PlaylistUploadStatus status, Prepared? prepared) = await PrepareAsync(
            userId,
            uploadId,
            request,
            cancellationToken);
        if (prepared is null)
        {
            return new PlaylistUploadPreviewResult(status);
        }

        PlaylistFileContent file = prepared.File;
        IReadOnlyList<ImportedPlaylist> playlists = file.Playlists ?? [];
        if (file.Table is { } table)
        {
            MappedTable mapped = PlaylistTableMapper.Map(
                table,
                MappingOf(table, prepared.Preset, request.Columns, prepared.Presets).Mapping,
                file.DefaultName);
            if (mapped.Problems.Any(problem => problem.Code != MappingProblemCode.NoSongs))
            {
                return new PlaylistUploadPreviewResult(
                    PlaylistUploadStatus.Ok,
                    PlaylistImportPreview.Of(PlaylistFileStatus.InvalidMapping));
            }

            playlists = mapped.Playlists;
        }

        return new PlaylistUploadPreviewResult(
            PlaylistUploadStatus.Ok,
            await imports.PreviewAsync(file.Format, playlists, cancellationToken));
    }

    public async Task<PresetCreateResult> SavePresetAsync(
        Guid userId,
        Guid uploadId,
        string? name,
        PlaylistMappingRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        (PlaylistUploadStatus status, Prepared? prepared) = await PrepareAsync(
            userId,
            uploadId,
            request,
            cancellationToken);
        if (prepared is null)
        {
            return PresetCreateResult.Of(status switch
            {
                PlaylistUploadStatus.NotFound => PresetCreateStatus.UploadNotFound,
                PlaylistUploadStatus.PresetNotFound => PresetCreateStatus.PresetNotFound,
                _ => PresetCreateStatus.NoTable,
            });
        }

        if (prepared.File.Table is not { } table)
        {
            return PresetCreateResult.Of(PresetCreateStatus.NoTable);
        }

        IReadOnlyList<ColumnMapping> mapping =
            MappingOf(table, prepared.Preset, request.Columns, prepared.Presets).Mapping;
        var columns = table.Columns.ToDictionary(
            column => column.Key,
            StringComparer.Ordinal);
        List<PresetColumn> saved = [.. mapping
            .Where(column => column.Field != PlaylistField.Ignore && columns.ContainsKey(column.Column))
            .Select(column => new PresetColumn(
                column.Field,
                [table.HasHeader ? columns[column.Column].Name ?? column.Column : column.Column]))];
        return await presets.CreateAsync(
            userId,
            name,
            table.Format == PlaylistFileFormat.Json,
            table.Delimiter,
            table.Format == PlaylistFileFormat.Json ? null : table.HasHeader,
            saved,
            cancellationToken);
    }

    public bool Remove(Guid userId, Guid uploadId)
    {
        return store.Remove(userId, uploadId);
    }

    /// <summary>
    /// The mapping for the table: the preset asked for, the mapping of the user, or the proposed one with its preset.
    /// </summary>
    private static (PlaylistImportPreset? Preset, IReadOnlyList<ColumnMapping> Mapping) MappingOf(
        PlaylistTable table,
        PlaylistImportPreset? preset,
        IReadOnlyList<ColumnMapping>? columns,
        IReadOnlyList<PlaylistImportPreset> all)
    {
        if (preset is not null)
        {
            return (preset, PresetMatcher.Apply(table, preset));
        }

        return columns is null ? PlaylistFileReader.Propose(table, all) : (null, columns);
    }

    private PlaylistMappingView View(
        PlaylistFileContent file,
        PlaylistTable table,
        PlaylistImportPreset? preset,
        IReadOnlyList<ColumnMapping>? columns,
        IReadOnlyList<PlaylistImportPreset> all)
    {
        (PlaylistImportPreset? applied, IReadOnlyList<ColumnMapping> mapping) = MappingOf(table, preset, columns, all);
        MappedTable mapped = PlaylistTableMapper.Map(table, mapping, file.DefaultName);
        return new PlaylistMappingView(
            table,
            applied?.Id,
            PresetMatcher.Detect(table, all),
            mapped.Mapping,
            [.. mapped.Songs.Take(options.Value.MappingPreviewSongs)],
            mapped.Songs.Count,
            mapped.Playlists.Count,
            mapped.Problems);
    }

    /// <summary>
    /// The upload read with the options of the request and of its preset.
    /// </summary>
    private async Task<(PlaylistUploadStatus Status, Prepared? Prepared)> PrepareAsync(
        Guid userId,
        Guid uploadId,
        PlaylistMappingRequest request,
        CancellationToken cancellationToken)
    {
        if (store.Find(userId, uploadId) is not { } upload)
        {
            return (PlaylistUploadStatus.NotFound, null);
        }

        IReadOnlyList<PlaylistImportPreset> all = await presets.AllAsync(userId, cancellationToken);
        PlaylistImportPreset? preset = null;
        TableOptions tableOptions = request.Options;
        if (request.PresetId is { } presetId)
        {
            preset = all.FirstOrDefault(candidate => candidate.Id == presetId);
            if (preset is null)
            {
                return (PlaylistUploadStatus.PresetNotFound, null);
            }

            tableOptions = new TableOptions(
                preset.Delimiter ?? tableOptions.Delimiter,
                preset.HasHeader ?? tableOptions.HasHeader);
        }

        PlaylistFileContent? file = PlaylistFileReader.Open(upload.Content, upload.FileName, tableOptions);
        if (file is null)
        {
            // The same bytes were read at the upload; another separator may leave no line with content.
            return (PlaylistUploadStatus.NoTable, null);
        }

        if (preset is not null && file.Table is { } table && !PresetMatcher.Fits(preset, table))
        {
            return (PlaylistUploadStatus.PresetNotFound, null);
        }

        return (PlaylistUploadStatus.Ok, new Prepared(upload, file, preset, all));
    }

    private sealed record Prepared(
        PlaylistUpload Upload,
        PlaylistFileContent File,
        PlaylistImportPreset? Preset,
        IReadOnlyList<PlaylistImportPreset> Presets);
}
