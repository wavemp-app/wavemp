using WaveMP.Data.Entities;

namespace WaveMP.Core.Devices.Themes;

/// <summary>
/// A theme with the variant to show of it.
/// </summary>
/// <param name="ThemeId">Id of the theme, e.g. <c>petal</c>; the clients show their default theme for an id they do
/// not know.</param>
/// <param name="Appearance">Which variant of a theme with a light and a dark variant is shown.</param>
public sealed record ThemeChoice(string ThemeId, ThemeAppearance Appearance);
