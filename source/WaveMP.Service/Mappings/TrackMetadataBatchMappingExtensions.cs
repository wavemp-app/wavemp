using WaveMP.Core.Images.Covers;
using WaveMP.Core.Metadata.Artists;
using WaveMP.Core.Metadata.Tags;
using WaveMP.Core.Scanning.Edits;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class TrackMetadataBatchMappingExtensions
{
    /// <summary>
    /// The changes of the request: members it contains, also with null, become changes; missing ones stay.
    /// </summary>
    public static TagChanges ToChanges(this TrackMetadataBatchChangesDto? changes)
    {
        if (changes is null)
        {
            return TagChanges.None;
        }

        return new TagChanges
        {
            ArtistCredits = changes.HasArtists
                ? new TagChange<IReadOnlyList<ArtistName>>([.. (changes.Artists ?? [])
                    .Select(artist => new ArtistName(artist.Name, artist.Role.ToEntity()))])
                : null,
            Album = changes.HasAlbum ? new TagChange<string?>(changes.Album) : null,
            AlbumArtistCredits = changes.HasAlbumArtists
                ? TrackMetadataMappingExtensions.ToAlbumArtistChange(changes.AlbumArtists)
                : null,
            Year = changes.HasYear ? new TagChange<int?>(changes.Year) : null,
            DiscNumber = changes.HasDiscNumber ? new TagChange<int?>(changes.DiscNumber) : null,
            Genre = changes.HasGenre ? new TagChange<string?>(changes.Genre) : null,
            Mood = changes.HasMood ? new TagChange<string?>(changes.Mood) : null,
        };
    }

    public static TrackMetadataBatchRequest ToRequest(this PreviewTrackMetadataBatchDto request)
    {
        return new TrackMetadataBatchRequest(
            request.TrackIds,
            request.Changes.ToChanges(),
            request.NumberInSelectionOrder,
            request.SetCover);
    }

    public static TrackMetadataBatchRequest ToRequest(this UpdateTrackMetadataBatchDto request)
    {
        return new TrackMetadataBatchRequest(
            request.TrackIds,
            request.Changes.ToChanges(),
            request.NumberInSelectionOrder,
            request.Cover is not null);
    }

    public static TrackMetadataBatchPreviewDto ToDto(this TrackMetadataBatchPreview preview)
    {
        return new TrackMetadataBatchPreviewDto
        {
            TrackCount = preview.Tracks.Count,
            EditableCount = preview.EditableCount,
            NoAudioCount = preview.NoAudioCount,
            NotWritableCount = preview.NotWritableCount,
            MissingCount = preview.MissingCount,
            ChangedTrackCount = preview.ChangedTrackCount,
            Values = preview.Values.ToDto(),
            Changes = [.. preview.Changes.Select(change => new TrackMetadataFieldChangeDto
            {
                Field = change.Field.ToDto(),
                TrackCount = change.TrackCount,
            })],
            Tracks = [.. preview.Tracks.Select(track => new TrackMetadataBatchTrackDto
            {
                TrackId = track.TrackId,
                Title = track.Title,
                Status = track.Status.ToDto(),
                TrackNumber = track.TrackNumber,
                ChangedFields = [.. track.ChangedFields.Select(field => field.ToDto())],
            })],
        };
    }

    public static TrackMetadataSelectionDto ToDto(this TrackMetadataSelection selection)
    {
        return new TrackMetadataSelectionDto
        {
            Artists = new SharedMetadataArtistsDto
            {
                State = State(selection.Artists.IsShared),
                Artists = [.. (selection.Artists.Value ?? []).Select(artist => new ArtistNameDto
                {
                    Name = artist.Name,
                    Role = artist.Role.ToDto(),
                })],
            },
            Album = Text(selection.Album),
            AlbumArtists = new SharedMetadataNamesDto
            {
                State = State(selection.AlbumArtists.IsShared),
                Names = [.. selection.AlbumArtists.Value ?? []],
            },
            Year = Number(selection.Year),
            DiscNumber = Number(selection.DiscNumber),
            Genre = Text(selection.Genre),
            Mood = Text(selection.Mood),
        };
    }

    /// <summary>
    /// The result of the tags with the outcome of the cover per track (the tracks the covers were set for, by id).
    /// </summary>
    public static TrackMetadataBatchResultDto ToDto(
        this TrackMetadataBatchResult result,
        IReadOnlyDictionary<Guid, LibraryCoverSaveResult> covers)
    {
        IReadOnlyList<TrackMetadataBatchItemDto> tracks = [.. result.Items.Select(item => new TrackMetadataBatchItemDto
        {
            TrackId = item.TrackId,
            Outcome = item.Outcome.ToDto(),
            ChangedFields = [.. item.ChangedFields.Select(field => field.ToDto())],
            Cover = covers.TryGetValue(item.TrackId, out LibraryCoverSaveResult? cover)
                ? cover.ToCoverOutcome()
                : TrackCoverOutcomeDto.NotSet,
        })];
        return new TrackMetadataBatchResultDto
        {
            WrittenCount = result.WrittenCount,
            UnchangedCount = result.UnchangedCount,
            SkippedCount = result.SkippedCount,
            CoverCount = tracks.Count(track => track.Cover is TrackCoverOutcomeDto.MediaFolder
                or TrackCoverOutcomeDto.DataFolder),
            CoverFailedCount = tracks.Count(track => track.Cover == TrackCoverOutcomeDto.Failed),
            Tracks = tracks,
        };
    }

    public static TrackCoverOutcomeDto ToCoverOutcome(this LibraryCoverSaveResult result)
    {
        return result switch
        {
            { Status: LibraryCoverSaveStatus.Saved, Storage: LibraryImageStorage.MediaFolder } =>
                TrackCoverOutcomeDto.MediaFolder,
            { Status: LibraryCoverSaveStatus.Saved } => TrackCoverOutcomeDto.DataFolder,
            _ => TrackCoverOutcomeDto.Failed,
        };
    }

    public static TrackMetadataBatchFieldDto ToDto(this TrackMetadataBatchField field)
    {
        return field switch
        {
            TrackMetadataBatchField.Artists => TrackMetadataBatchFieldDto.Artists,
            TrackMetadataBatchField.Album => TrackMetadataBatchFieldDto.Album,
            TrackMetadataBatchField.AlbumArtists => TrackMetadataBatchFieldDto.AlbumArtists,
            TrackMetadataBatchField.Year => TrackMetadataBatchFieldDto.Year,
            TrackMetadataBatchField.TrackNumber => TrackMetadataBatchFieldDto.TrackNumber,
            TrackMetadataBatchField.DiscNumber => TrackMetadataBatchFieldDto.DiscNumber,
            TrackMetadataBatchField.Genre => TrackMetadataBatchFieldDto.Genre,
            TrackMetadataBatchField.Mood => TrackMetadataBatchFieldDto.Mood,
            TrackMetadataBatchField.Cover => TrackMetadataBatchFieldDto.Cover,
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown field."),
        };
    }

    public static TrackMetadataBatchOutcomeDto ToDto(this TrackMetadataBatchOutcome outcome)
    {
        return outcome switch
        {
            TrackMetadataBatchOutcome.Written => TrackMetadataBatchOutcomeDto.Written,
            TrackMetadataBatchOutcome.Unchanged => TrackMetadataBatchOutcomeDto.Unchanged,
            TrackMetadataBatchOutcome.NoAudio => TrackMetadataBatchOutcomeDto.NoAudio,
            TrackMetadataBatchOutcome.NotWritable => TrackMetadataBatchOutcomeDto.NotWritable,
            TrackMetadataBatchOutcome.NotFound => TrackMetadataBatchOutcomeDto.NotFound,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown outcome."),
        };
    }

    private static MetadataValueStateDto State(bool shared)
    {
        return shared ? MetadataValueStateDto.Same : MetadataValueStateDto.Different;
    }

    private static SharedMetadataTextDto Text(SharedMetadataValue<string> value)
    {
        return new SharedMetadataTextDto { State = State(value.IsShared), Value = value.Value };
    }

    private static SharedMetadataNumberDto Number(SharedMetadataValue<int?> value)
    {
        return new SharedMetadataNumberDto { State = State(value.IsShared), Value = value.Value };
    }
}
