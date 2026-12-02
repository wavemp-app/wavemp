using WaveMP.Core.Library.Groups;
using WaveMP.Data.Projections;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class ListGroupMappingExtensions
{
    public static ListGroupDto ToDto(this ListGroup group)
    {
        ListItemGroup item = group.Group;
        return new ListGroupDto
        {
            Key = item.Key,
            Kind = item.Kind.ToDto(),
            Position = group.Position,
            Count = group.Count,
            Album = item.Album?.ToReference(),
            Artist = item.Artist is { } artist ? new ArtistReferenceDto { Id = artist.Id, Name = artist.Name } : null,
            Genre = item.Genre is { } genre ? new GenreReferenceDto { Id = genre.Id, Name = genre.Name } : null,
            Letter = item.Letter,
            Year = item.Year,
            HasCover = item.Album?.HasCover ?? false,
        };
    }

    public static ListItemGroupDto ToDto(this ListItemGroup group)
    {
        return new ListItemGroupDto
        {
            Key = group.Key,
            Kind = group.Kind.ToDto(),
            Album = group.Album?.ToReference(),
            Artist = group.Artist is { } artist ? new ArtistReferenceDto { Id = artist.Id, Name = artist.Name } : null,
            Genre = group.Genre is { } genre ? new GenreReferenceDto { Id = genre.Id, Name = genre.Name } : null,
            Letter = group.Letter,
            Year = group.Year,
            HasCover = group.Album?.HasCover ?? false,
        };
    }

    /// <summary>
    /// The group of the entry with the id as DTO; null for an entry without group.
    /// </summary>
    public static ListItemGroupDto? GroupOf(this IReadOnlyDictionary<Guid, ListItemGroup> groups, Guid id)
    {
        return groups.TryGetValue(id, out ListItemGroup? group) ? group.ToDto() : null;
    }

    public static ListGroupKindDto ToDto(this ListGroupKind kind)
    {
        return kind switch
        {
            ListGroupKind.Album => ListGroupKindDto.Album,
            ListGroupKind.Artist => ListGroupKindDto.Artist,
            ListGroupKind.Letter => ListGroupKindDto.Letter,
            ListGroupKind.Year => ListGroupKindDto.Year,
            ListGroupKind.Unknown => ListGroupKindDto.Unknown,
            ListGroupKind.Genre => ListGroupKindDto.Genre,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown group kind."),
        };
    }

    private static AlbumReferenceDto ToReference(this GroupAlbumRow album)
    {
        return new AlbumReferenceDto
        {
            Id = album.Id,
            Title = album.Title,
            Artist = LibraryMappingExtensions.ToReference(album.ArtistId, album.ArtistName),
            Artists = album.AllArtists.ToDtos(),
            IsCompilation = album.IsCompilation,
        };
    }
}
