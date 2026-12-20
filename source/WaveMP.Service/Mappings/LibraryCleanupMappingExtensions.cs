using WaveMP.Core.Cleanup.Categories;
using WaveMP.Core.Cleanup.Plans;
using WaveMP.Core.Cleanup.Services;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class LibraryCleanupMappingExtensions
{
    public static LibraryCleanupDto ToDto(this CleanupOverview overview)
    {
        return new LibraryCleanupDto
        {
            Categories = [.. overview.Categories.Select(category => new LibraryCleanupCategorySummaryDto
            {
                Category = category.Category.ToDto(),
                FileCount = category.FileCount,
                TotalSizeBytes = category.TotalSize,
                IsPreselected = category.IsPreselected,
                Removals = [.. category.Removals.Select(removal => removal.ToDto())],
            })],
            FileCount = overview.FileCount,
            TotalSizeBytes = overview.TotalSize,
            CheckedAt = overview.CheckedAt,
        };
    }

    public static LibraryCleanupFileDto ToDto(this CleanupItem item)
    {
        return new LibraryCleanupFileDto
        {
            Path = item.Path,
            SourceId = item.SourceId,
            SourceName = item.SourceName,
            SizeBytes = item.Size,
            ModifiedAt = item.ModifiedAt,
            Removal = item.Removal.ToDto(),
        };
    }

    public static LibraryCleanupResultDto ToDto(this CleanupRemovalResult result)
    {
        return new LibraryCleanupResultDto
        {
            Categories = [.. result.Categories.Select(category => new LibraryCleanupCategoryResultDto
            {
                Category = category.Category.ToDto(),
                RemovedCount = category.RemovedCount,
                RemovedSizeBytes = category.RemovedSize,
                FailedCount = category.FailedCount,
            })],
            RemovedCount = result.RemovedCount,
            RemovedSizeBytes = result.RemovedSize,
            FailedCount = result.FailedCount,
        };
    }

    public static LibraryCleanupCategoryDto ToDto(this CleanupCategory category)
    {
        return category switch
        {
            CleanupCategory.UnusedPictures => LibraryCleanupCategoryDto.UnusedPictures,
            CleanupCategory.UnusedLyrics => LibraryCleanupCategoryDto.UnusedLyrics,
            CleanupCategory.ReplacedPictureCopies => LibraryCleanupCategoryDto.ReplacedPictureCopies,
            CleanupCategory.ReplacedLyricsCopies => LibraryCleanupCategoryDto.ReplacedLyricsCopies,
            CleanupCategory.OnlineCoversWithoutOwner => LibraryCleanupCategoryDto.OnlineCoversWithoutOwner,
            CleanupCategory.EmptyFolders => LibraryCleanupCategoryDto.EmptyFolders,
            CleanupCategory.Leftovers => LibraryCleanupCategoryDto.Leftovers,
            CleanupCategory.Cache => LibraryCleanupCategoryDto.Cache,
            CleanupCategory.UnknownFiles => LibraryCleanupCategoryDto.UnknownFiles,
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Unknown clean-up category."),
        };
    }

    public static CleanupCategory ToCategory(this LibraryCleanupCategoryDto category)
    {
        return category switch
        {
            LibraryCleanupCategoryDto.UnusedPictures => CleanupCategory.UnusedPictures,
            LibraryCleanupCategoryDto.UnusedLyrics => CleanupCategory.UnusedLyrics,
            LibraryCleanupCategoryDto.ReplacedPictureCopies => CleanupCategory.ReplacedPictureCopies,
            LibraryCleanupCategoryDto.ReplacedLyricsCopies => CleanupCategory.ReplacedLyricsCopies,
            LibraryCleanupCategoryDto.OnlineCoversWithoutOwner => CleanupCategory.OnlineCoversWithoutOwner,
            LibraryCleanupCategoryDto.EmptyFolders => CleanupCategory.EmptyFolders,
            LibraryCleanupCategoryDto.Leftovers => CleanupCategory.Leftovers,
            LibraryCleanupCategoryDto.Cache => CleanupCategory.Cache,
            LibraryCleanupCategoryDto.UnknownFiles => CleanupCategory.UnknownFiles,
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Unknown clean-up category."),
        };
    }

    public static LibraryCleanupRemovalDto ToDto(this CleanupRemoval removal)
    {
        return removal switch
        {
            CleanupRemoval.Trash => LibraryCleanupRemovalDto.Trash,
            CleanupRemoval.Delete => LibraryCleanupRemovalDto.Delete,
            CleanupRemoval.Clear => LibraryCleanupRemovalDto.Clear,
            _ => throw new ArgumentOutOfRangeException(nameof(removal), removal, "Unknown clean-up removal."),
        };
    }
}
