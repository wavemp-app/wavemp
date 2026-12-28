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

    [TestCase("https://shop.example/search?q={query}", true)]
    [TestCase("http://192.168.1.20:8080/find/{query}", true)]
    [TestCase("https://shop.example/{query}/all?x={query}", true)]
    [TestCase("https://shop.example/search?q=", false)]
    [TestCase("https://shop.example/search?q={Query}", false)]
    [TestCase("ftp://shop.example/{query}", false)]
    [TestCase("javascript:alert({query})", false)]
    [TestCase("shop.example/search?q={query}", false)]
    [TestCase("/search?q={query}", false)]
    [TestCase("https://user:secret@shop.example/?q={query}", false)]
    [TestCase("", false)]
    [TestCase(null, false)]
    [TestCase("https://shop.example/#{query}", true)]
    [TestCase("http://{query}", false)]
    [TestCase("http://{query}/", false)]
    [TestCase("http://{query}.evil.com/", false)]
    [TestCase("https://shop.{query}.example/search", false)]
    [TestCase("https://shop.example:{query}/search", false)]
    [TestCase("https://{query}@shop.example/", false)]
    [TestCase("https://shop.example?q={query}", true)]
    public void IsValidUrlTemplate_AbsoluteHttpAddressWithPlaceholder(string? template, bool expected)
    {
        SearchServiceSettingsValidator.IsValidUrlTemplate(template).Should().Be(expected);
    }

    [TestCase("https://shop.example/\n{query}")]
    [TestCase("https://shop.example/\r{query}")]
    [TestCase("https://shop.example/\t{query}")]
    [TestCase("https://shop.example/ {query}")]
    [TestCase("https://shop.example/?q={query}\0")]
    [TestCase("https://shop.example/\u2028{query}")]
    [TestCase("https://shop.example/\u2029{query}")]
    [TestCase("https://shop.example/\u200B{query}")]
    [TestCase("https://shop.example/\u00A0{query}")]
    [TestCase("https://shop.example/\u007F{query}")]
    [TestCase("https://shop\u00ADexample/{query}")]
    public void IsValidUrlTemplate_WhitespaceControlOrFormatCharacter_IsInvalid(string template)
    {
        SearchServiceSettingsValidator.IsValidUrlTemplate(template).Should().BeFalse();
    }

    [Test]
    public void Validate_TemplateWithATrailingNullCharacter_IsInvalidAfterNormalizing()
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
                SettingsErrorReason.Invalid));
    }

    [Test]
    public void IsValidUrlTemplate_TooLong_IsInvalid()
    {
        string template = "https://shop.example/?q={query}&x="
            + new string('a', SearchServiceSettingsValidator.MaxUrlTemplateLength);

        SearchServiceSettingsValidator.IsValidUrlTemplate(template).Should().BeFalse();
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
                SettingsErrorReason.Invalid),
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
