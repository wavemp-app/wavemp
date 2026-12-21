using WaveMP.Core.Organizing.Automatic;
using WaveMP.Data.Entities;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class AutoOrganizeMappingExtensions
{
    public static AutoOrganizeQueueEntryDto ToDto(this AutoOrganizeQueueItem item)
    {
        return new AutoOrganizeQueueEntryDto
        {
            TrackId = item.Entry.TrackId,
            Title = item.Entry.Title,
            Artist = LibraryMappingExtensions.ToReference(item.Entry.ArtistId, item.Entry.ArtistName),
            SourceId = item.Entry.SourceId,
            SourceName = item.Entry.SourceName,
            DirectoryPath = item.Entry.DirectoryPath,
            BaseName = item.Entry.BaseName,
            Trigger = OrganizeOperationMappingExtensions.MapEnum<AutoOrganizeTrigger, AutoOrganizeTriggerDto>(
                item.Entry.Trigger),
            Wait = OrganizeOperationMappingExtensions.MapEnum<AutoOrganizeWait, AutoOrganizeWaitDto>(item.Wait),
            QueuedAt = item.Entry.QueuedAt,
            ChangedAt = item.Entry.ChangedAt,
            DueAt = item.Entry.DueAt,
            CheckedAt = item.Entry.CheckedAt,
        };
    }
}
