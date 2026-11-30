namespace WaveMP.Core.Images.Moves;

/// <summary>
/// What a run of the move of pictures from the data folder into the media folder did.
/// </summary>
/// <param name="Moved">Pictures that lie next to the media files now and were removed from the data folder.</param>
/// <param name="Kept">Pictures that stay in the data folder: their place is taken, the folder cannot be written or
/// there is no unambiguous place; each one is logged with its reason.</param>
public sealed record LibraryImageMoveSummary(int Moved, int Kept)
{
    public static LibraryImageMoveSummary Empty { get; } = new(0, 0);

    public LibraryImageMoveSummary Add(LibraryImageMoveSummary other)
    {
        return new LibraryImageMoveSummary(Moved + other.Moved, Kept + other.Kept);
    }
}
