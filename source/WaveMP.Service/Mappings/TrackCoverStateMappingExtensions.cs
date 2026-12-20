using WaveMP.Core.Images.Covers;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class TrackCoverStateMappingExtensions
{
    public static TrackCoverStateDto ToDto(this TrackCoverState state)
    {
        return new TrackCoverStateDto
        {
            Shown = state.Shown switch
            {
                TrackShownCover.Album => TrackShownCoverDto.Album,
                TrackShownCover.Own => TrackShownCoverDto.Own,
                _ => TrackShownCoverDto.None,
            },
            Own = state.Own switch
            {
                TrackOwnCoverKind.File => TrackOwnCoverKindDto.File,
                TrackOwnCoverKind.DataFolder => TrackOwnCoverKindDto.DataFolder,
                TrackOwnCoverKind.Embedded => TrackOwnCoverKindDto.Embedded,
                _ => TrackOwnCoverKindDto.None,
            },
            AlbumHasPicture = state.AlbumHasPicture,
        };
    }
}
