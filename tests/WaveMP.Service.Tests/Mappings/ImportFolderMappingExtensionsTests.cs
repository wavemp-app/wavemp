using System.Text.Json;
using AwesomeAssertions;
using WaveMP.Core.Imports.Folders;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Validations;
using WaveMP.Data.Entities;
using WaveMP.Service.Dtos;
using WaveMP.Service.Mappings;

namespace WaveMP.Service.Tests.Mappings;

[TestFixture]
public class ImportFolderMappingExtensionsTests
{
    [Test]
    public void ToDto_EveryErrorCode_IsTheCodeTheNoteInFailedNames()
    {
        foreach (ImportErrorCode code in Enum.GetValues<ImportErrorCode>())
        {
            JsonSerializer.Serialize(code.ToDto())
                .Should().Be($"\"{ImportFailureNotes.CodeOf(code)}\"", $"the note names {code} like the API");
        }
    }

    [Test]
    public void ToDto_EveryStateAndOrigin_IsMapped()
    {
        Enum.GetValues<ImportFolderState>().Select(state => state.ToDto().ToString())
            .Should().Equal("Disabled", "Missing", "NotWritable", "Watching");
        ImportOrigin.Folder.ToDto().Should().Be(ImportOriginDto.Folder);
    }

    [Test]
    public void ToDto_Status_CopiesEveryValue()
    {
        DateTimeOffset checkedAt = DateTimeOffset.UnixEpoch.AddDays(1);

        ImportFolderStatusDto dto = new ImportFolderStatus("/import", ImportFolderState.Watching, true, 2, 3, checkedAt)
            .ToDto();

        dto.Should().BeEquivalentTo(new ImportFolderStatusDto
        {
            Path = "/import",
            State = ImportFolderStateDto.Watching,
            FileEvents = true,
            WaitingCount = 2,
            FailedCount = 3,
            LastCheckedAt = checkedAt,
        });
    }

    [Test]
    public void ToCommand_Request_KeepsMissingValuesMissing()
    {
        UpdateImportFolderSettingsCommand command = new UpdateImportFolderSettingsDto
        {
            DuplicateHandling = ImportDuplicateHandlingDto.Skip,
        }.ToCommand();

        command.Should().Be(new UpdateImportFolderSettingsCommand(null, null, ImportDuplicateHandling.Skip));
    }

    [Test]
    public void ToDto_Settings_CopiesEveryValue()
    {
        ImportFolderSettingsDto dto = new ImportFolderSettings
        {
            Enabled = false,
            PollingIntervalSeconds = 30,
            DuplicateHandling = ImportDuplicateHandling.Skip,
        }.ToDto();

        (dto.Enabled, dto.PollingIntervalSeconds, dto.DuplicateHandling)
            .Should().Be((false, 30, ImportDuplicateHandlingDto.Skip));
    }

    [Test]
    public void ToJsonName_EveryField_IsTheNameOfTheRequest()
    {
        Enum.GetValues<ImportFolderSettingsField>().Select(field => field.ToJsonName())
            .Should().Equal("pollingIntervalSeconds", "duplicateHandling");
    }
}
