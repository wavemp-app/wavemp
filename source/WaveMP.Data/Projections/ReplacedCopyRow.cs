namespace WaveMP.Data.Projections;

/// <summary>
/// The copy of a replaced picture or of replaced lyrics in the data folder.
/// </summary>
/// <param name="Id">Id of the entry.</param>
/// <param name="CopyPath">Path of the copy relative to the folder of the copies, separated by <c>/</c>.</param>
public sealed record ReplacedCopyRow(Guid Id, string CopyPath);
