using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.Playlists.Imports.Presets;
using WaveMP.Core.Playlists.Imports.Tables;
using WaveMP.Core.Playlists.Imports.Uploads;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class PlaylistUploadMappingExtensions
{
    public static PlaylistUploadDto ToDto(
        this PlaylistUpload upload,
        PlaylistFileFormat format,
        PlaylistMappingView? view)
    {
        return new PlaylistUploadDto
        {
            Id = upload.Id,
            FileName = upload.FileName,
            Format = format.ToDto(),
            ExpiresAt = upload.ExpiresAt,
            Mapping = view?.ToDto(),
        };
    }

    public static PlaylistMappingDto ToDto(this PlaylistMappingView view)
    {
        return new PlaylistMappingDto
        {
            Delimiter = view.Table.Delimiter?.ToDto(),
            HasHeader = view.Table.HasHeader,
            RowCount = view.Table.Rows.Count,
            Columns = [.. view.Table.Columns.Zip(view.Mapping, (column, mapping) => new PlaylistTableColumnDto
            {
                Key = column.Key,
                Name = column.Name,
                Samples = column.Samples,
                Field = mapping.Field.ToDto(),
            })],
            PresetId = view.PresetId,
            DetectedPresets = [.. view.DetectedPresets.Select(preset => new PlaylistImportPresetReferenceDto
            {
                Id = preset.Id,
                Name = preset.Name,
                Kind = preset.Kind.ToDto(),
            })],
            Songs = [.. view.Samples.Select(song => new MappedSongDto
            {
                Title = song.Song.Title,
                Artists = song.Song.Artists,
                Album = song.Song.Album,
                AlbumArtist = song.AlbumArtist,
                DurationMilliseconds = song.Song.Duration is { } duration
                    ? (long)Math.Round(duration.TotalMilliseconds)
                    : null,
                TrackNumber = song.TrackNumber,
                Year = song.Year,
                Isrc = song.Isrc,
                Path = song.Song.Path,
                Position = song.Position,
                Playlist = song.Playlist,
            })],
            SongCount = view.SongCount,
            PlaylistCount = view.PlaylistCount,
            Problems = [.. view.Problems.Select(problem => new MappingProblemDto
            {
                Code = problem.Code switch
                {
                    MappingProblemCode.TitleRequired => MappingProblemCodeDto.TitleRequired,
                    MappingProblemCode.DuplicateField => MappingProblemCodeDto.DuplicateField,
                    _ => MappingProblemCodeDto.NoSongs,
                },
                Field = problem.Field?.ToDto(),
            })],
            CanImport = view.Problems.Count == 0,
        };
    }

    public static PlaylistImportPresetDto ToDto(this PlaylistImportPreset preset)
    {
        return new PlaylistImportPresetDto
        {
            Id = preset.Id,
            Name = preset.Name,
            Kind = preset.Kind.ToDto(),
            TableKind = preset.Json ? PlaylistTableKindDto.Json : PlaylistTableKindDto.Delimited,
            Delimiter = preset.Delimiter?.ToDto(),
            HasHeader = preset.HasHeader,
            Columns = [.. preset.Columns.Select(column => new PlaylistImportPresetColumnDto
            {
                Field = column.Field.ToDto(),
                Names = column.Names,
            })],
            Sources = preset.Sources,
        };
    }

    public static PlaylistMappingRequest ToEntity(this PlaylistMappingRequestDto? request)
    {
        if (request is null)
        {
            return PlaylistMappingRequest.Proposed;
        }

        return new PlaylistMappingRequest(
            new TableOptions(request.Delimiter?.ToEntity(), request.HasHeader),
            string.IsNullOrWhiteSpace(request.PresetId) ? null : request.PresetId.Trim(),
            request.Columns is null
                ? null
                : [.. request.Columns.Select(column => new ColumnMapping(column.Column, column.Field.ToEntity()))]);
    }

    public static PlaylistFileFormatDto ToDto(this PlaylistFileFormat format)
    {
        return format switch
        {
            PlaylistFileFormat.M3u => PlaylistFileFormatDto.M3u,
            PlaylistFileFormat.Csv => PlaylistFileFormatDto.Csv,
            PlaylistFileFormat.AppleMusicLibrary => PlaylistFileFormatDto.AppleMusicLibrary,
            PlaylistFileFormat.Tsv => PlaylistFileFormatDto.Tsv,
            PlaylistFileFormat.Json => PlaylistFileFormatDto.Json,
            PlaylistFileFormat.Wpl => PlaylistFileFormatDto.Wpl,
            PlaylistFileFormat.Asx => PlaylistFileFormatDto.Asx,
            PlaylistFileFormat.Pls => PlaylistFileFormatDto.Pls,
            PlaylistFileFormat.B4s => PlaylistFileFormatDto.B4s,
            PlaylistFileFormat.Zpl => PlaylistFileFormatDto.Zpl,
            PlaylistFileFormat.Xspf => PlaylistFileFormatDto.Xspf,
            PlaylistFileFormat.Jspf => PlaylistFileFormatDto.Jspf,
            PlaylistFileFormat.Spotify => PlaylistFileFormatDto.Spotify,
            PlaylistFileFormat.AppleMusic => PlaylistFileFormatDto.AppleMusic,
            PlaylistFileFormat.YouTube => PlaylistFileFormatDto.YouTube,
            PlaylistFileFormat.Plex => PlaylistFileFormatDto.Plex,
            PlaylistFileFormat.Jellyfin => PlaylistFileFormatDto.Jellyfin,
            PlaylistFileFormat.Emby => PlaylistFileFormatDto.Emby,
            PlaylistFileFormat.Subsonic => PlaylistFileFormatDto.Subsonic,
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown format."),
        };
    }

    public static PlaylistFieldDto ToDto(this PlaylistField field)
    {
        return field switch
        {
            PlaylistField.Ignore => PlaylistFieldDto.Ignore,
            PlaylistField.Title => PlaylistFieldDto.Title,
            PlaylistField.Artists => PlaylistFieldDto.Artists,
            PlaylistField.Album => PlaylistFieldDto.Album,
            PlaylistField.AlbumArtist => PlaylistFieldDto.AlbumArtist,
            PlaylistField.Duration => PlaylistFieldDto.Duration,
            PlaylistField.TrackNumber => PlaylistFieldDto.TrackNumber,
            PlaylistField.Year => PlaylistFieldDto.Year,
            PlaylistField.Isrc => PlaylistFieldDto.Isrc,
            PlaylistField.Path => PlaylistFieldDto.Path,
            PlaylistField.Position => PlaylistFieldDto.Position,
            PlaylistField.Playlist => PlaylistFieldDto.Playlist,
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown field."),
        };
    }

    public static PlaylistField ToEntity(this PlaylistFieldDto field)
    {
        return field switch
        {
            PlaylistFieldDto.Ignore => PlaylistField.Ignore,
            PlaylistFieldDto.Title => PlaylistField.Title,
            PlaylistFieldDto.Artists => PlaylistField.Artists,
            PlaylistFieldDto.Album => PlaylistField.Album,
            PlaylistFieldDto.AlbumArtist => PlaylistField.AlbumArtist,
            PlaylistFieldDto.Duration => PlaylistField.Duration,
            PlaylistFieldDto.TrackNumber => PlaylistField.TrackNumber,
            PlaylistFieldDto.Year => PlaylistField.Year,
            PlaylistFieldDto.Isrc => PlaylistField.Isrc,
            PlaylistFieldDto.Path => PlaylistField.Path,
            PlaylistFieldDto.Position => PlaylistField.Position,
            PlaylistFieldDto.Playlist => PlaylistField.Playlist,
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown field."),
        };
    }

    public static TableDelimiterDto ToDto(this TableDelimiter delimiter)
    {
        return delimiter switch
        {
            TableDelimiter.Comma => TableDelimiterDto.Comma,
            TableDelimiter.Semicolon => TableDelimiterDto.Semicolon,
            TableDelimiter.Tab => TableDelimiterDto.Tab,
            TableDelimiter.Pipe => TableDelimiterDto.Pipe,
            _ => throw new ArgumentOutOfRangeException(nameof(delimiter), delimiter, "Unknown separator."),
        };
    }

    public static TableDelimiter ToEntity(this TableDelimiterDto delimiter)
    {
        return delimiter switch
        {
            TableDelimiterDto.Comma => TableDelimiter.Comma,
            TableDelimiterDto.Semicolon => TableDelimiter.Semicolon,
            TableDelimiterDto.Tab => TableDelimiter.Tab,
            TableDelimiterDto.Pipe => TableDelimiter.Pipe,
            _ => throw new ArgumentOutOfRangeException(nameof(delimiter), delimiter, "Unknown separator."),
        };
    }

    public static ValidationErrorCodeDto ToDto(this PresetValidationCode code)
    {
        return code switch
        {
            PresetValidationCode.Required => ValidationErrorCodeDto.Required,
            PresetValidationCode.MaxLength => ValidationErrorCodeDto.MaxLength,
            PresetValidationCode.InvalidFormat => ValidationErrorCodeDto.InvalidFormat,
            _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Unknown validation code."),
        };
    }

    public static PlaylistImportPresetKindDto ToDto(this PresetKind kind)
    {
        return kind == PresetKind.Personal ? PlaylistImportPresetKindDto.Personal : PlaylistImportPresetKindDto.Shipped;
    }
}
