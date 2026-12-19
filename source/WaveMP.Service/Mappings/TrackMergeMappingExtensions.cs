using WaveMP.Core.Merging.Duplicates;
using WaveMP.Core.Merging.Merges;
using WaveMP.Core.Merging.Splits;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class TrackMergeMappingExtensions
{
    public static TrackDuplicateDto ToDto(this TrackDuplicate duplicate)
    {
        TrackDuplicateRow song = duplicate.Song;
        return new TrackDuplicateDto
        {
            TrackId = song.TrackId,
            Title = song.Title,
            ArtistName = song.ArtistName,
            AlbumTitle = song.AlbumTitle,
            DurationMilliseconds = LibraryMappingExtensions.ToMilliseconds(song.Duration),
            HasAudio = song.HasAudio,
            HasVideo = song.HasVideo,
            DirectoryPath = song.DirectoryPath,
            BaseName = song.BaseName,
            MergeKind = duplicate.Kind.ToDto(),
        };
    }

    public static TrackDistinctionDto ToDistinctionDto(this TrackDuplicateRow song)
    {
        return new TrackDistinctionDto
        {
            TrackId = song.TrackId,
            Title = song.Title,
            ArtistName = song.ArtistName,
            AlbumTitle = song.AlbumTitle,
            DurationMilliseconds = LibraryMappingExtensions.ToMilliseconds(song.Duration),
            HasAudio = song.HasAudio,
            HasVideo = song.HasVideo,
            Origin = song.Origin == TrackDistinctionOrigin.Split
                ? TrackDistinctionOriginDto.Split
                : TrackDistinctionOriginDto.Dismissed,
            MarkedAt = song.MarkedAt ?? DateTimeOffset.MinValue,
        };
    }

    public static TrackMergeDto ToDto(this TrackMergePreview preview)
    {
        return new TrackMergeDto
        {
            TrackId = preview.TrackId,
            Kind = preview.Kind.ToDto(),
            Tracks = [.. preview.Songs.Select(song => song.ToDto(song.TrackId == preview.TrackId))],
            DirectoryPath = preview.DirectoryPath,
            BaseName = preview.BaseName,
            Files = [.. preview.Files.Select(file => new TrackMergeFileDto
            {
                Id = file.File.Id,
                TrackId = file.File.TrackId,
                Kind = file.File.Kind.ToDto(),
                RelativePath = file.File.RelativePath,
                NewRelativePath = file.NewRelativePath,
                Action = file.Action switch
                {
                    TrackMergeFileAction.Keep => TrackMergeFileActionDto.Keep,
                    TrackMergeFileAction.Move => TrackMergeFileActionDto.Move,
                    _ => TrackMergeFileActionDto.Trash,
                },
                SizeBytes = file.File.Size,
                Bitrate = file.File.Bitrate,
                DurationMilliseconds = LibraryMappingExtensions.ToMilliseconds(file.File.Duration),
                Width = file.File.Width,
                Height = file.File.Height,
                TagCount = file.File.TagCount,
            })],
            AudioFileId = preview.AudioFileId,
            VideoFileId = preview.VideoFileId,
            ProposedAudioFileId = preview.ProposedAudioFileId,
            ProposedVideoFileId = preview.ProposedVideoFileId,
            MovedPlayCount = preview.MovedPlays,
            MovedRatingCount = preview.MovedRatings,
            MovedPlaylistEntryCount = preview.MovedPlaylistEntries,
            MovedFavoriteCount = preview.MovedFavorites,
        };
    }

    public static TrackSplitDto ToDto(this TrackSplitPreview preview)
    {
        return new TrackSplitDto
        {
            Track = preview.Song.ToDto(stays: true),
            NewTrackId = preview.NewTrackId,
            BaseName = preview.BaseName,
            ProposedBaseName = preview.ProposedBaseName,
            Files = [.. preview.Files.Select(file => new TrackSplitFileDto
            {
                Id = file.File.Id,
                Kind = file.File.Kind.ToDto(),
                RelativePath = file.File.RelativePath,
                MovesToNewTrack = file.Moves,
                NewRelativePath = file.NewRelativePath,
                SizeBytes = file.File.Size,
            })],
        };
    }

    public static TrackMergeKindDto ToDto(this TrackMergeKind kind)
    {
        return kind == TrackMergeKind.AudioAndVideo ? TrackMergeKindDto.AudioAndVideo : TrackMergeKindDto.SameKind;
    }

    private static TrackMergeSongDto ToDto(this TrackMergeSong song, bool stays)
    {
        return new TrackMergeSongDto
        {
            TrackId = song.TrackId,
            Title = song.Title,
            ArtistName = song.ArtistName,
            DurationMilliseconds = LibraryMappingExtensions.ToMilliseconds(song.Duration),
            Stays = stays,
        };
    }
}
