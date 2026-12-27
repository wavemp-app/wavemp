using WaveMP.Core.Radio.Selections;
using WaveMP.Core.Radio.Stations;
using WaveMP.Data.Projections;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class RadioMappingExtensions
{
    public static RadioStation ToStation(this RadioStationDto dto)
    {
        RadioStationKind kind = dto.Kind switch
        {
            RadioStationKindDto.Personal => RadioStationKind.Personal,
            RadioStationKindDto.Genre => RadioStationKind.Genre,
            RadioStationKindDto.Mood => RadioStationKind.Mood,
            RadioStationKindDto.Artist => RadioStationKind.Artist,
            RadioStationKindDto.Album => RadioStationKind.Album,
            RadioStationKindDto.Track => RadioStationKind.Track,
            _ => throw new ArgumentOutOfRangeException(nameof(dto), dto.Kind, null),
        };
        return kind == RadioStationKind.Personal ? RadioStation.Personal : new RadioStation(kind, dto.SeedId);
    }

    public static RadioStationsDto ToDto(this RadioStationsRow row)
    {
        return new RadioStationsDto
        {
            Genres = [.. row.Genres.Select(genre => genre.ToDto(RadioStationKindDto.Genre))],
            Moods = [.. row.Moods.Select(mood => mood.ToDto(RadioStationKindDto.Mood))],
            Artists = [.. row.Artists.Select(artist => artist.ToDto(RadioStationKindDto.Artist))],
        };
    }

    public static RadioReasonDto ToDto(this RadioReason reason)
    {
        return reason switch
        {
            RadioReason.SameArtist => RadioReasonDto.SameArtist,
            RadioReason.RelatedArtist => RadioReasonDto.RelatedArtist,
            RadioReason.SameGenre => RadioReasonDto.SameGenre,
            RadioReason.CloseGenre => RadioReasonDto.CloseGenre,
            RadioReason.SameMood => RadioReasonDto.SameMood,
            RadioReason.SamePlaylist => RadioReasonDto.SamePlaylist,
            RadioReason.OftenHeardTogether => RadioReasonDto.OftenHeardTogether,
            RadioReason.OftenPlayed => RadioReasonDto.OftenPlayed,
            RadioReason.YourTaste => RadioReasonDto.YourTaste,
            RadioReason.Similar => RadioReasonDto.Similar,
            RadioReason.Discovery => RadioReasonDto.Discovery,
            RadioReason.PlayedEarlier => RadioReasonDto.PlayedEarlier,
            RadioReason.NoCloserSongs => RadioReasonDto.NoCloserSongs,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unknown reason."),
        };
    }

    private static RadioStationOptionDto ToDto(this RadioStationRow row, RadioStationKindDto kind)
    {
        return new RadioStationOptionDto
        {
            Kind = kind,
            Id = row.Id,
            Name = row.Name,
            TrackCount = row.TrackCount,
        };
    }
}
