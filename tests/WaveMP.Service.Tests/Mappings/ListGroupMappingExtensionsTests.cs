using AwesomeAssertions;
using WaveMP.Core.Library.Groups;
using WaveMP.Data.Projections;
using WaveMP.Service.Dtos;
using WaveMP.Service.Mappings;

namespace WaveMP.Service.Tests.Mappings;

[TestFixture]
public class ListGroupMappingExtensionsTests
{
    [Test]
    public void ToDto_AlbumGroup_MapsTheAlbumWithItsArtistAndCover()
    {
        var albumId = Guid.NewGuid();
        var artistId = Guid.NewGuid();
        ListGroup group = new(
            new ListItemGroup(
                $"album:{albumId}",
                ListGroupKind.Album,
                "F",
                new GroupAlbumRow(albumId, "First Album", artistId, "Alpha Band", false, true)),
            12,
            3);

        ListGroupDto dto = group.ToDto();

        dto.Should().BeEquivalentTo(new ListGroupDto
        {
            Key = $"album:{albumId}",
            Kind = ListGroupKindDto.Album,
            Position = 12,
            Count = 3,
            Album = new AlbumReferenceDto
            {
                Id = albumId,
                Title = "First Album",
                Artist = new ArtistReferenceDto { Id = artistId, Name = "Alpha Band" },
                Artists = [new ArtistCreditDto { Id = artistId, Name = "Alpha Band", Role = ArtistRoleDto.Main }],
                IsCompilation = false,
            },
            Letter = "F",
            HasCover = true,
        });
    }

    [Test]
    public void ToDto_CompilationWithoutArtist_HasNoArtist()
    {
        ListGroup group = new(
            new ListItemGroup(
                "album:hits",
                ListGroupKind.Album,
                "H",
                new GroupAlbumRow(Guid.NewGuid(), "Hits", null, null, true, false)),
            0,
            1);

        ListGroupDto dto = group.ToDto();

        dto.Album!.Artist.Should().BeNull();
        dto.Album.IsCompilation.Should().BeTrue();
        dto.HasCover.Should().BeFalse();
    }

    [Test]
    public void ToDto_ArtistGenreAndLetterGroups_HaveNoAlbumAndNoCover()
    {
        var artistId = Guid.NewGuid();
        var genreId = Guid.NewGuid();

        ListGroupDto artist = new ListGroup(
            new ListItemGroup(
                $"artist:{artistId}",
                ListGroupKind.Artist,
                "B",
                Artist: new GroupArtistRow(artistId, "Beta Singer")),
            4,
            2).ToDto();
        ListGroupDto genre = new ListGroup(
            new ListItemGroup(
                $"genre:{genreId}",
                ListGroupKind.Genre,
                "R",
                Genre: new GroupGenreRow(genreId, "Rock")),
            0,
            4).ToDto();
        ListGroupDto letter = new ListGroup(new ListItemGroup("#", ListGroupKind.Letter, "#"), 6, 9).ToDto();

        artist.Should().BeEquivalentTo(new
        {
            Key = $"artist:{artistId}",
            Kind = ListGroupKindDto.Artist,
            Album = (AlbumReferenceDto?)null,
            Artist = new { Id = artistId, Name = "Beta Singer" },
            Letter = "B",
            HasCover = false,
        });
        genre.Should().BeEquivalentTo(new
        {
            Key = $"genre:{genreId}",
            Kind = ListGroupKindDto.Genre,
            Genre = new { Id = genreId, Name = "Rock" },
            Artist = (ArtistReferenceDto?)null,
            HasCover = false,
        });
        letter.Should().BeEquivalentTo(new
        {
            Key = "#",
            Kind = ListGroupKindDto.Letter,
            Position = 6,
            Count = 9,
            Letter = "#",
            Album = (AlbumReferenceDto?)null,
            Artist = (ArtistReferenceDto?)null,
            HasCover = false,
        });
    }

    [Test]
    public void ToDto_ItemGroup_CarriesTheSameValuesAsTheGroupOfTheGroupEndpoint()
    {
        var albumId = Guid.NewGuid();
        ListItemGroup item = new(
            $"album:{albumId}",
            ListGroupKind.Album,
            "F",
            new GroupAlbumRow(albumId, "First Album", null, null, false, true),
            Year: 2001);

        ListItemGroupDto dto = item.ToDto();
        ListGroupDto group = new ListGroup(item, 0, 1).ToDto();

        dto.Should().BeEquivalentTo(group, options => options.Excluding(g => g.Position).Excluding(g => g.Count));
    }

    [Test]
    public void GroupOf_EntryWithAndWithoutGroup_IsItsGroupOrNull()
    {
        var withGroup = Guid.NewGuid();
        Dictionary<Guid, ListItemGroup> groups = new()
        {
            [withGroup] = new ListItemGroup("year:1999", ListGroupKind.Year, Year: 1999),
        };

        groups.GroupOf(withGroup).Should().BeEquivalentTo(new { Key = "year:1999", Kind = ListGroupKindDto.Year });
        groups.GroupOf(Guid.NewGuid()).Should().BeNull();
    }

    [Test]
    public void ToDto_EveryKind_HasItsOwnValue()
    {
        Enum.GetValues<ListGroupKind>().Select(kind => kind.ToDto())
            .Should().OnlyHaveUniqueItems().And.HaveCount(Enum.GetValues<ListGroupKindDto>().Length);
    }
}
