using Microsoft.AspNetCore.Mvc;
using WaveMP.Core.Images.Covers;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Extensions;

public static class LibraryCoverControllerExtensions
{
    /// <summary>
    /// The answer to setting the picture of an album or song: where it is kept, or the problem why it was not set.
    /// </summary>
    public static ActionResult<LibraryCoverDto> CoverResult(
        this ControllerBase controller,
        LibraryCoverSaveResult result,
        ProblemCodeDto notFound)
    {
        return result switch
        {
            { Status: LibraryCoverSaveStatus.Saved, Storage: { } storage } => controller.Ok(new LibraryCoverDto
            {
                Storage = storage == LibraryImageStorage.MediaFolder
                    ? LibraryImageStorageDto.MediaFolder
                    : LibraryImageStorageDto.DataFolder,
            }),
            { Status: LibraryCoverSaveStatus.NotFound } =>
                controller.Problem(notFound, StatusCodes.Status404NotFound),
            { Status: LibraryCoverSaveStatus.UnsupportedFormat } => controller.Problem(
                ProblemCodeDto.CoverUnsupportedFormat,
                StatusCodes.Status415UnsupportedMediaType),
            { Status: LibraryCoverSaveStatus.Unreadable } => controller.Problem(
                ProblemCodeDto.CoverUnreadable,
                StatusCodes.Status422UnprocessableEntity),
            { Status: LibraryCoverSaveStatus.VersionNotFound } => controller.Problem(
                ProblemCodeDto.PictureVersionNotFound,
                StatusCodes.Status404NotFound),
            { Status: LibraryCoverSaveStatus.VersionDamaged } => controller.Problem(
                ProblemCodeDto.PictureVersionDamaged,
                StatusCodes.Status422UnprocessableEntity),
            { Status: LibraryCoverSaveStatus.NoEmbeddedCover } => controller.Problem(
                ProblemCodeDto.CoverNoEmbedded,
                StatusCodes.Status409Conflict),
            { Status: LibraryCoverSaveStatus.BackupFailed } => controller.Problem(
                ProblemCodeDto.PictureBackupFailed,
                StatusCodes.Status503ServiceUnavailable),
            _ => controller.Problem(ProblemCodeDto.ServiceUnavailable, StatusCodes.Status503ServiceUnavailable),
        };
    }
}
