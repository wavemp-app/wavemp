namespace WaveMP.Core.Playlists.Imports.Tables;

/// <summary>
/// A problem of a mapping.
/// </summary>
/// <param name="Code">What is wrong.</param>
/// <param name="Field">The field it concerns, for <see cref="MappingProblemCode.DuplicateField"/>.</param>
public sealed record MappingProblem(MappingProblemCode Code, PlaylistField? Field = null);
