using System.Globalization;
using Microsoft.Extensions.Options;
using WaveMP.Core.Playlists.Imports.Tables;
using WaveMP.Core.Playlists.Options;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;
using StoredPreset = WaveMP.Data.Entities.PlaylistImportPreset;

namespace WaveMP.Core.Playlists.Imports.Presets;

internal sealed class PlaylistImportPresetService(
    IPlaylistImportPresetRepository presets,
    TimeProvider timeProvider,
    IOptions<PlaylistOptions> options) : IPlaylistImportPresetService
{
    public async Task<Page<PlaylistImportPreset>> ListAsync(
        Guid userId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<PlaylistImportPreset> all = await AllAsync(userId, cancellationToken);
        return new Page<PlaylistImportPreset>([.. all.Skip(offset).Take(limit)], offset, limit, all.Count);
    }

    public async Task<IReadOnlyList<PlaylistImportPreset>> AllAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<StoredPreset> personal = await presets.ListAsync(userId, cancellationToken);
        return [.. ShippedPresets.All, .. personal.Select(ToPreset)];
    }

    public async Task<PlaylistImportPreset?> GetAsync(
        Guid userId,
        string id,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(id, out Guid presetId))
        {
            return ShippedPresets.All.FirstOrDefault(preset => preset.Id == id);
        }

        StoredPreset? stored = await presets.FindAsync(presetId, userId, cancellationToken);
        return stored is null ? null : ToPreset(stored);
    }

    public async Task<PresetCreateResult> CreateAsync(
        Guid userId,
        string? name,
        bool json,
        TableDelimiter? delimiter,
        bool? hasHeader,
        IReadOnlyList<PresetColumn> columns,
        CancellationToken cancellationToken = default)
    {
        string normalized = name?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
        {
            return PresetCreateResult.Invalid(PresetCreateResult.NameField, PresetValidationCode.Required);
        }

        if (normalized.Length > StoredPreset.NameMaxLength)
        {
            return PresetCreateResult.Invalid(
                PresetCreateResult.NameField,
                PresetValidationCode.MaxLength,
                StoredPreset.NameMaxLength);
        }

        if (normalized.Any(char.IsControl))
        {
            return PresetCreateResult.Invalid(PresetCreateResult.NameField, PresetValidationCode.InvalidFormat);
        }

        List<PlaylistImportPresetColumn> stored = [.. columns
            .Where(column => column.Field != PlaylistField.Ignore)
            .SelectMany(column => column.Names
                .Where(columnName => !string.IsNullOrWhiteSpace(columnName))
                .Select(columnName => new PlaylistImportPresetColumn
                {
                    Field = column.Field.ToString(),
                    Name = columnName.Trim(),
                }))];
        if (!stored.Any(column => column.Field == nameof(PlaylistField.Title)))
        {
            return PresetCreateResult.Invalid(PresetCreateResult.ColumnsField, PresetValidationCode.Required);
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        StoredPreset preset = new()
        {
            Id = Guid.CreateVersion7(now),
            UserId = userId,
            Name = normalized,
            Json = json,
            Delimiter = delimiter?.ToString(),
            HasHeader = hasHeader,
            Columns = stored,
            CreatedAt = now,
        };
        try
        {
            if (!await presets.AddAsync(preset, options.Value.MaxImportPresetsPerUser, cancellationToken))
            {
                return PresetCreateResult.Of(PresetCreateStatus.LimitReached);
            }
        }
        catch (UserNotFoundException)
        {
            return PresetCreateResult.Of(PresetCreateStatus.UserNotFound);
        }

        return new PresetCreateResult(PresetCreateStatus.Created, ToPreset(preset));
    }

    public Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        return presets.DeleteAsync(id, userId, cancellationToken);
    }

    /// <summary>
    /// The preset of a stored one; a field or separator whose name is unknown is ignored.
    /// </summary>
    internal static PlaylistImportPreset ToPreset(StoredPreset stored)
    {
        return new PlaylistImportPreset(
            stored.Id.ToString("D", CultureInfo.InvariantCulture),
            stored.Name,
            PresetKind.Personal,
            stored.Json,
            Enum.TryParse(stored.Delimiter, false, out TableDelimiter delimiter) ? delimiter : null,
            stored.HasHeader,
            [.. stored.Columns.Select(column => new PresetColumn(
                Enum.TryParse(column.Field, false, out PlaylistField field) ? field : PlaylistField.Ignore,
                [column.Name]))],
            []);
    }
}
