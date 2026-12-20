namespace WaveMP.Data.Projections;

/// <summary>
/// The pictures of an artist as far as the lists need them: which sources are there, their versions and the credit
/// of the online picture. Which one is shown follows from the priority picture in the artist folder, uploaded picture,
/// online picture; without any of them the clients show their placeholder.
/// </summary>
/// <param name="LocalFileId">The picture file in the artist folder, if the scan found one.</param>
/// <param name="LocalModifiedAt">Time of the last change of that file.</param>
/// <param name="UploadedPictureId">Id of the uploaded picture, if there is one.</param>
/// <param name="OnlinePicture">The online picture an admin took over, if there is one.</param>
/// <param name="MusicBrainzArtistId">The MusicBrainz artist an admin chose in the online lookup.</param>
public sealed record ArtistPictureRow(
    Guid? LocalFileId,
    DateTimeOffset? LocalModifiedAt,
    Guid? UploadedPictureId,
    ArtistOnlinePictureRow? OnlinePicture,
    Guid? MusicBrainzArtistId);
