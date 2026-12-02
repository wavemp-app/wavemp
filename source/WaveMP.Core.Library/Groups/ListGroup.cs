namespace WaveMP.Core.Library.Groups;

/// <summary>
/// A group of a list: the run of consecutive entries of one <see cref="ListItemGroup"/>. The lists are sorted so that
/// the entries of a group are always consecutive, so every group appears once.
/// </summary>
/// <param name="Group">The group of its entries.</param>
/// <param name="Position">Index of the first entry of the group in the list, starting at 0; the offset of the list at
/// which the group starts.</param>
/// <param name="Count">Number of entries of the group.</param>
public sealed record ListGroup(ListItemGroup Group, int Position, int Count);
