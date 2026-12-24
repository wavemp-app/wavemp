using AwesomeAssertions;
using WaveMP.Core.Playlists.Imports.Presets;
using WaveMP.Core.Playlists.Imports.Tables;

namespace WaveMP.Core.Playlists.Tests.Imports.Presets;

[TestFixture]
public class PresetMatcherTests
{
    private static readonly PlaylistImportPreset _shipped = Preset(
        "tool",
        PresetKind.Shipped,
        null,
        new PresetColumn(PlaylistField.Title, ["Song Title"]),
        new PresetColumn(PlaylistField.Ignore, ["Tool ID"]));

    [Test]
    public void Detect_TableWithAllColumnsOfAPreset_RecognizesIt()
    {
        PlaylistTable table = Table("song-title;TOOL id;Other\nA;1;x\n");

        PresetMatcher.Detect(table, [_shipped]).Should().Equal(_shipped);
        PresetMatcher.Apply(table, _shipped).Select(column => column.Field)
            .Should().Equal(PlaylistField.Title, PlaylistField.Ignore, PlaylistField.Ignore);
    }

    [Test]
    public void Detect_TableWithoutAColumnOfThePreset_DoesNotRecognizeIt()
    {
        PresetMatcher.Detect(Table("Song Title;Other\nA;x\n"), [_shipped]).Should().BeEmpty();
    }

    [Test]
    public void Detect_SeveralPresets_PutsTheOneWithMoreColumnsAndThenThePersonalOneFirst()
    {
        PlaylistImportPreset personal = Preset(
            "00000000-0000-0000-0000-000000000001",
            PresetKind.Personal,
            null,
            new PresetColumn(PlaylistField.Title, ["Song Title"]),
            new PresetColumn(PlaylistField.Artists, ["Tool ID"]));
        PlaylistImportPreset small = Preset(
            "small",
            PresetKind.Shipped,
            null,
            new PresetColumn(PlaylistField.Title, ["Song Title"]));

        PresetMatcher.Detect(Table("Song Title;Tool ID\nA;1\n"), [small, _shipped, personal])
            .Should().Equal(personal, _shipped, small);
    }

    [Test]
    public void Detect_PresetWithoutHeaderLine_IsNeverRecognizedButAppliesByNumber()
    {
        PlaylistImportPreset numbered = Preset(
            "numbered",
            PresetKind.Personal,
            false,
            new PresetColumn(PlaylistField.Artists, ["1"]),
            new PresetColumn(PlaylistField.Title, ["2"]));
        PlaylistTable table = DelimitedTableReader.Read("Band;Song\n", new TableOptions(null, false), false)!;

        PresetMatcher.Detect(table, [numbered]).Should().BeEmpty();
        PresetMatcher.Apply(table, numbered).Select(column => column.Field)
            .Should().Equal(PlaylistField.Artists, PlaylistField.Title);
    }

    [Test]
    public void Fits_JsonPreset_IsOnlyForJsonTables()
    {
        PlaylistImportPreset json = _shipped with { Json = true };

        PresetMatcher.Fits(json, Table("Song Title\nA\n")).Should().BeFalse();
        PresetMatcher.Detect(Table("Song Title;Tool ID\nA;1\n"), [json]).Should().BeEmpty();
    }

    private static PlaylistTable Table(string text)
    {
        return DelimitedTableReader.Read(text, new TableOptions(TableDelimiter.Semicolon, true), false)!;
    }

    private static PlaylistImportPreset Preset(
        string id,
        PresetKind kind,
        bool? hasHeader,
        params PresetColumn[] columns)
    {
        return new PlaylistImportPreset(id, id, kind, false, null, hasHeader, columns, []);
    }
}
