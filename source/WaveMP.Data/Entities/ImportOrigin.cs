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
}
