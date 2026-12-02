namespace WaveMP.Data.Projections;

/// <summary>
/// What a group of a list shows of its genre.
/// </summary>
/// <param name="Id">Id of the genre.</param>
/// <param name="Name">Name of the genre.</param>
public sealed record GroupGenreRow(Guid Id, string Name);
