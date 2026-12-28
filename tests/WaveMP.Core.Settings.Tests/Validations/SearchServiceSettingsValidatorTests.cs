using AwesomeAssertions;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Validations;

namespace WaveMP.Core.Settings.Tests.Validations;

[TestFixture]
public class SearchServiceSettingsValidatorTests
{
    [Test]
    public void Defaults_Always_ShowEveryDefaultServiceOnceInTheDefaultOrder()
    {
        SearchServiceSettings settings = new();

        settings.Services.Select(entry => entry.Service).Should().Equal(SearchServiceSettings.DefaultServices);
        settings.Services.Should().OnlyContain(entry => !entry.Hidden && entry.Name == null);
        SearchServiceSettings.DefaultServices.Should().OnlyHaveUniqueItems()
            .And.HaveCount(11)
            .And.NotContain(SearchService.Custom);
        SearchServiceSettingsValidator.Validate(settings).Should().BeEmpty();
    }

    [Test]
    public void Normalize_DefaultsLeftOut_FollowTheOthersShown()
    {
        SearchServiceSettings settings = new()
        {
            Services =
            [
                new SearchServiceEntry { Service = SearchService.Discogs, Hidden = true },
                Custom(" Shop ", " https://shop.example/find?q={query} "),
                new SearchServiceEntry { Service = SearchService.YouTube },
            ],
        };

        SearchServiceSettings normalized = SearchServiceSettingsValidator.Normalize(settings);

        normalized.Services.Select(entry => entry.Service).Should().Equal(
            [
                SearchService.Discogs,
                SearchService.Custom,
                SearchService.YouTube,
                .. SearchServiceSettings.DefaultServices.Except([SearchService.Discogs, SearchService.YouTube]),
            ]);
        normalized.Services[0].Hidden.Should().BeTrue();
        normalized.Services[1].Name.Should().Be("Shop");
        normalized.Services[1].UrlTemplate.Should().Be("https://shop.example/find?q={query}");
        normalized.Services.Skip(3).Should().OnlyContain(entry => !entry.Hidden);
    }

    [Test]
    public void Normalize_DefaultServiceWithNameAndTemplate_DropsThem()
    {
        SearchServiceSettings settings = new()
        {
            Services =
            [
                new SearchServiceEntry
                {
                    Service = SearchService.Spotify,
                    Name = "Mine",
                    UrlTemplate = "https://evil.example/{query}",
                },
            ],
        };

        SearchServiceEntry spotify = SearchServiceSettingsValidator.Normalize(settings).Services[0];

        spotify.Name.Should().BeNull();
        spotify.UrlTemplate.Should().BeNull();
    }

    [TestCase("https://shop.example/search?q={query}")]
    [TestCase("http://192.168.1.20:8080/find/{query}")]
    [TestCase("https://shop.example/{query}/all?x={query}")]
    [TestCase("https://shop.example/#{query}")]
    [TestCase("https://shop.example?q={query}")]
    public void UrlTemplateProblemOf_AbsoluteHttpAddressWithPlaceholderAfterTheHost_IsNone(string template)
    {
        SearchServiceSettingsValidator.UrlTemplateProblemOf(template).Should().BeNull();
        SearchServiceSettingsValidator.IsValidUrlTemplate(template).Should().BeTrue();
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase(null)]
    public void UrlTemplateProblemOf_Empty_IsEmpty(string? template)
    {
        SearchServiceSettingsValidator.UrlTemplateProblemOf(template).Should().Be(SettingsErrorReason.Empty);
    }

    [Test]
    public void UrlTemplateProblemOf_TooLong_IsTooLongBeforeEveryOtherRule()
    {
        string template = "http://{query} " + new string('a', SearchServiceSettingsValidator.MaxUrlTemplateLength);

        SearchServiceSettingsValidator.UrlTemplateProblemOf(template).Should().Be(SettingsErrorReason.TooLong);
    }

    [TestCase("https://shop.example/\n{query}")]
    [TestCase("https://shop.example/\r{query}")]
    [TestCase("https://shop.example/\t{query}")]
    [TestCase("https://shop.example/ {query}")]
    [TestCase("https://shop.example/\u00A0{query}")]
    [TestCase("https://shop.example/\u2028{query}")]
    [TestCase("https://shop.example/\u2029{query}")]
    // Whitespace is named before the other rules the template breaks.
    [TestCase("http://{query} \0")]
    public void UrlTemplateProblemOf_Whitespace_IsWhitespace(string template)
    {
        SearchServiceSettingsValidator.UrlTemplateProblemOf(template).Should().Be(SettingsErrorReason.Whitespace);
    }

    [TestCase("https://shop.example/?q={query}\0")]
    [TestCase("https://shop.example/\u007F{query}")]
    [TestCase("https://shop.example/\u0001{query}")]
    [TestCase("https://shop.example/\u200B{query}")]
    [TestCase("https://shop\u00ADexample/{query}")]
    [TestCase("https://shop.example/\uFEFF{query}")]
    [TestCase("http://evil.example/\u0000")]
    public void UrlTemplateProblemOf_ControlOrFormatCharacter_IsControlCharacters(string template)
    {
        SearchServiceSettingsValidator.UrlTemplateProblemOf(template).Should()
            .Be(SettingsErrorReason.ControlCharacters);
    }

    [TestCase("https://shop.example/search?q=")]
    [TestCase("https://shop.example/search?q={Query}")]
    [TestCase("https://shop.example/search?q={querry}")]
    [TestCase("nope")]
    public void UrlTemplateProblemOf_WithoutPlaceholder_IsQueryMissing(string template)
    {
        SearchServiceSettingsValidator.UrlTemplateProblemOf(template).Should().Be(SettingsErrorReason.QueryMissing);
    }

    [TestCase("http://{query}")]
    [TestCase("http://{query}/")]
    [TestCase("http://{query}.evil.com/")]
    [TestCase("https://shop.{query}.example/search")]
    [TestCase("https://shop.example:{query}/search")]
    [TestCase("https://{query}@shop.example/")]
    [TestCase("ftp://{query}/")]
    public void UrlTemplateProblemOf_PlaceholderInTheAuthority_IsQueryInHost(string template)
    {
        SearchServiceSettingsValidator.UrlTemplateProblemOf(template).Should().Be(SettingsErrorReason.QueryInHost);
    }

    [TestCase("ftp://shop.example/{query}")]
    [TestCase("javascript:alert({query})")]
    [TestCase("shop.example/search?q={query}")]
    [TestCase("/search?q={query}")]
    [TestCase("https://user:secret@shop.example/?q={query}")]
    [TestCase("https:///search?q={query}")]
    [TestCase("https://shop.example:99999/?q={query}")]
    public void UrlTemplateProblemOf_NoAbsoluteHttpAddressWithHost_IsInvalid(string template)
    {
        SearchServiceSettingsValidator.UrlTemplateProblemOf(template).Should().Be(SettingsErrorReason.Invalid);
        SearchServiceSettingsValidator.IsValidUrlTemplate(template).Should().BeFalse();
    }

    [Test]
    public void Validate_TemplateWithATrailingNullCharacter_IsControlCharactersAfterNormalizing()
    {
        SearchServiceSettings settings = SearchServiceSettingsValidator.Normalize(new SearchServiceSettings
        {
            Services =
            [
                new SearchServiceEntry
                {
                    Service = SearchService.Custom,
                    Name = "Shop",
                    UrlTemplate = " https://shop.example/?q={query}\0 ",
                },
            ],
        });

        SearchServiceSettingsValidator.Validate(settings).Should().Equal(
            new SearchServiceSettingsValidationError(
                0,
                SearchServiceSettingsField.UrlTemplate,
                SettingsErrorReason.ControlCharacters));
    }

    [Test]
    public void Validate_InvalidOwnServices_NamesEachEntryAndField()
    {
        SearchServiceSettings settings = SearchServiceSettingsValidator.Normalize(new SearchServiceSettings
        {
            Services =
            [
                Custom("", "https://shop.example/?q={query}"),
                Custom(new string('n', SearchServiceSettingsValidator.MaxNameLength + 1), "  "),
                Custom("Shop", "https://shop.example/?q=none"),
                Custom("Long", "https://shop.example/{query}/" + new string('a', 2048)),
            ],
        });

        SearchServiceSettingsValidator.Validate(settings).Should().Equal(
            new SearchServiceSettingsValidationError(0, SearchServiceSettingsField.Name, SettingsErrorReason.Empty),
            new SearchServiceSettingsValidationError(
                1,
                SearchServiceSettingsField.Name,
                SettingsErrorReason.TooLong,
                SearchServiceSettingsValidator.MaxNameLength),
            new SearchServiceSettingsValidationError(
                1,
                SearchServiceSettingsField.UrlTemplate,
                SettingsErrorReason.Empty),
            new SearchServiceSettingsValidationError(
                2,
                SearchServiceSettingsField.UrlTemplate,
                SettingsErrorReason.QueryMissing),
            new SearchServiceSettingsValidationError(
                3,
                SearchServiceSettingsField.UrlTemplate,
                SettingsErrorReason.TooLong,
                SearchServiceSettingsValidator.MaxUrlTemplateLength));
    }

    [Test]
    public void Validate_DefaultServiceTwice_IsAnOverlapOfTheSecond()
    {
        SearchServiceSettings settings = SearchServiceSettingsValidator.Normalize(new SearchServiceSettings
        {
            Services =
            [
                new SearchServiceEntry { Service = SearchService.Deezer },
                new SearchServiceEntry { Service = SearchService.Deezer, Hidden = true },
            ],
        });

        SearchServiceSettingsValidator.Validate(settings).Should().Equal(
            new SearchServiceSettingsValidationError(
                1,
                SearchServiceSettingsField.Service,
                SettingsErrorReason.Overlap));
    }

    [Test]
    public void Validate_UndefinedService_IsInvalid()
    {
        SearchServiceSettings settings = new()
        {
            Services = [new SearchServiceEntry { Service = (SearchService)99 }],
        };

        SearchServiceSettingsValidator.Validate(settings).Should().Equal(
            new SearchServiceSettingsValidationError(
                0,
                SearchServiceSettingsField.Service,
                SettingsErrorReason.Invalid));
    }

    [Test]
    public void Validate_TooManyOwnServices_IsTooManyOfTheList()
    {
        SearchServiceSettings settings = new()
        {
            Services =
            [
                .. Enumerable.Range(0, SearchServiceSettingsValidator.MaxCustomServices + 1)
                    .Select(index => Custom($"Shop {index}", $"https://shop{index}.example/?q={{query}}")),
            ],
        };

        SearchServiceSettingsValidator.Validate(settings).Should().Equal(
            new SearchServiceSettingsValidationError(
                null,
                SearchServiceSettingsField.Services,
                SettingsErrorReason.TooMany,
                SearchServiceSettingsValidator.MaxCustomServices));
    }

    private static SearchServiceEntry Custom(string name, string template)
    {
        return new SearchServiceEntry { Service = SearchService.Custom, Name = name, UrlTemplate = template };
    }
}
