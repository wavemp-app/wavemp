namespace WaveMP.Service.Dtos;

/// <summary>
/// The picture of an artist: the picture file in its folder (Local), else the picture an admin uploaded (Uploaded),
/// else the picture an admin took over from the online lookup (Online), else none (clients show their placeholder).
/// An artist has exactly one picture: uploading or taking over a picture writes the picture file into the folder of the
/// artist (the earlier one goes to the trash); the data folder keeps one only for artists without a folder.
/// </summary>
public sealed class ArtistPictureDto
{
    public required ArtistPictureKindDto Kind { get; init; }

    /// <summary>
    /// Version of the shown picture with Local, Uploaded and Online, otherwise null. It changes whenever another
    /// picture is shown, so clients can use it as part of their cache key.
    /// </summary>
    public string? Version { get; init; }

    /// <summary>
    /// Whether the scan found a picture file in the folder of the artist.
    /// </summary>
    public required bool HasLocalPicture { get; init; }

    /// <summary>
    /// Whether an admin uploaded a picture; it is hidden while there is a picture file in the folder of the artist.
    /// </summary>
    public required bool HasUploadedPicture { get; init; }

    /// <summary>
    /// Whether an admin took over an online picture; it is hidden while there is a picture file in the folder of the
    /// artist or an uploaded picture.
    /// </summary>
    public required bool HasOnlinePicture { get; init; }

    /// <summary>
    /// The credit of the online picture whenever one is stored, also while it is hidden.
    /// </summary>
    public ArtistPictureCreditDto? OnlineCredit { get; init; }

    /// <summary>
    /// The MusicBrainz artist an admin chose in the online lookup, if any.
    /// </summary>
    public Guid? MusicBrainzArtistId { get; init; }
}
