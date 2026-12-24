namespace WaveMP.Core.Playlists.Imports.Tables;

/// <summary>
/// How a delimited table is read; a value that is <c>null</c> is detected from the file.
/// </summary>
/// <param name="Delimiter">The separator of the fields.</param>
/// <param name="HasHeader">Whether the first line names the columns.</param>
public sealed record TableOptions(TableDelimiter? Delimiter = null, bool? HasHeader = null)
{
    public static readonly TableOptions Detect = new();
}
