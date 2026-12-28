using AwesomeAssertions;
using WaveMP.Core.SearchLinks.Links;
using WaveMP.Core.Settings.Groups;

namespace WaveMP.Core.SearchLinks.Tests.Links;

[TestFixture]
public class SearchLinkComposerTests
{
    [Test]
    public void Compose_Defaults_LinksEveryDefaultServiceInTheDefaultOrder()
    {
        SearchLinkSet links = SearchLinkComposer.Compose(
            new SearchServiceSettings(),
            SearchSubjectKind.Song,
            "Daft Punk",
            "One More Time");

        links.Query.Should().Be("Daft Punk One More Time");
        links.Links.Select(link => link.Service).Should().Equal(SearchServiceSettings.DefaultServices);
        links.Links.Should().OnlyContain(link => link.Name == null);
        links.Links.Select(link => link.Url).Should().Equal(
            "https://www.youtube.com/results?search_query=Daft%20Punk%20One%20More%20Time",
            "https://music.youtube.com/search?q=Daft%20Punk%20One%20More%20Time",
            "https://music.apple.com/search?term=Daft%20Punk%20One%20More%20Time",
            "https://music.amazon.com/search/Daft%20Punk%20One%20More%20Time",
            "https://open.spotify.com/search/Daft%20Punk%20One%20More%20Time",
            "https://www.deezer.com/search/Daft%20Punk%20One%20More%20Time",
            "https://tidal.com/search?q=Daft%20Punk%20One%20More%20Time",
            "https://www.qobuz.com/us-en/search?q=Daft%20Punk%20One%20More%20Time",
            "https://bandcamp.com/search?q=Daft%20Punk%20One%20More%20Time",
            "https://musicbrainz.org/search?query=Daft%20Punk%20One%20More%20Time&type=recording&method=indexed",
            "https://www.discogs.com/search/?q=Daft%20Punk%20One%20More%20Time&type=all");
    }

    [Test]
    public void Compose_Album_SearchesTheAlbumPagesOfMusicBrainzAndDiscogs()
    {
        SearchLinkSet links = SearchLinkComposer.Compose(
            new SearchServiceSettings(),
            SearchSubjectKind.Album,
            "Daft Punk",
            "Discovery");

        links.Links.Single(link => link.Service == SearchService.MusicBrainz).Url.Should().Be(
            "https://musicbrainz.org/search?query=Daft%20Punk%20Discovery&type=release_group&method=indexed");
        links.Links.Single(link => link.Service == SearchService.Discogs).Url.Should().Be(
            "https://www.discogs.com/search/?q=Daft%20Punk%20Discovery&type=master");
        links.Links.Single(link => link.Service == SearchService.Spotify).Url.Should().Be(
            "https://open.spotify.com/search/Daft%20Punk%20Discovery");
    }

    [Test]
    public void Compose_HiddenOrderedAndOwnServices_FollowTheSettings()
    {
        SearchServiceSettings settings = new()
        {
            Services =
            [
                new SearchServiceEntry
                {
                    Service = SearchService.Custom,
                    Name = "Record Shop",
                    UrlTemplate = "https://shop.example/find?text={query}&lang=de",
                },
                new SearchServiceEntry { Service = SearchService.Bandcamp },
                new SearchServiceEntry { Service = SearchService.YouTube, Hidden = true },
                new SearchServiceEntry
                {
                    Service = SearchService.Custom,
                    Name = "Hidden Shop",
                    UrlTemplate = "https://hidden.example/?q={query}",
                    Hidden = true,
                },
                new SearchServiceEntry { Service = SearchService.Deezer },
            ],
        };

        SearchLinkSet links = SearchLinkComposer.Compose(settings, SearchSubjectKind.Song, "Die Ärzte", "Westerland");

        links.Links.Should().Equal(
            new SearchLink(
                SearchService.Custom,
                "Record Shop",
                "https://shop.example/find?text=Die%20%C3%84rzte%20Westerland&lang=de"),
            new SearchLink(SearchService.Bandcamp, null, "https://bandcamp.com/search?q=Die%20%C3%84rzte%20Westerland"),
            new SearchLink(SearchService.Deezer, null, "https://www.deezer.com/search/Die%20%C3%84rzte%20Westerland"));
    }

    [Test]
    public void Compose_EveryServiceHidden_HasNoLinks()
    {
        SearchServiceSettings settings = new()
        {
            Services =
            [
                .. SearchServiceSettings.DefaultServices
                    .Select(service => new SearchServiceEntry { Service = service, Hidden = true }),
            ],
        };

        SearchLinkComposer.Compose(settings, SearchSubjectKind.Song, null, "Title").Links.Should().BeEmpty();
    }

    [Test]
    public void Compose_WithoutArtist_SearchesTheTitleAlone()
    {
        SearchLinkSet links = SearchLinkComposer.Compose(
            new SearchServiceSettings(),
            SearchSubjectKind.Album,
            null,
            "Bravo Hits 100");

        links.Query.Should().Be("Bravo Hits 100");
        links.Links[0].Url.Should().Be("https://www.youtube.com/results?search_query=Bravo%20Hits%20100");
    }
}
