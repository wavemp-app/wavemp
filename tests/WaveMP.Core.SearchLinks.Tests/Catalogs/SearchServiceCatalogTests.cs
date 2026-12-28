using AwesomeAssertions;
using WaveMP.Core.SearchLinks.Catalogs;
using WaveMP.Core.SearchLinks.Links;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Validations;

namespace WaveMP.Core.SearchLinks.Tests.Catalogs;

[TestFixture]
public class SearchServiceCatalogTests
{
    [Test]
    public void TemplateOf_EveryDefaultService_IsAValidHttpsTemplateForSongsAndAlbums()
    {
        foreach (SearchService service in SearchServiceSettings.DefaultServices)
        {
            foreach (SearchSubjectKind kind in Enum.GetValues<SearchSubjectKind>())
            {
                string? template = SearchServiceCatalog.TemplateOf(service, kind);

                template.Should().NotBeNull($"{service} {kind}");
                template.Should().StartWith("https://");
                SearchServiceSettingsValidator.IsValidUrlTemplate(template).Should().BeTrue($"{service} {kind}");
            }
        }
    }

    [Test]
    public void TemplateOf_Custom_IsNone()
    {
        SearchServiceCatalog.TemplateOf(SearchService.Custom, SearchSubjectKind.Song).Should().BeNull();
    }
}
