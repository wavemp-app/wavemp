namespace WaveMP.Data.Entities;

/// <summary>
/// Where a file of the import pipeline came from. Stored as its name.
/// </summary>
public enum ImportOrigin
{
    /// <summary>
    /// Uploaded through the API, e.g. from the web app.
    /// </summary>
    Upload,

    /// <summary>
    /// Taken from the watched import folder (<c>IMPORT_PATH</c>, <c>/import</c> in the container), e.g. a share of the
    /// NAS; see <see cref="ImportItem.OriginPath"/>.
    /// </summary>
    Folder,

    /// <summary>
    /// Encoded from a track of a ripped audio CD (see <see cref="CdRip"/>); the file waits in the staging folder like
    /// an upload.
    /// </summary>
    Cd,
}
