namespace WaveMP.Core.Settings.Groups;

/// <summary>
/// Changes the settings of "Search on ...". The list replaces the current one; <c>null</c> keeps it.
/// </summary>
public sealed record UpdateSearchServiceSettingsCommand(IReadOnlyList<SearchServiceEntry>? Services = null);
