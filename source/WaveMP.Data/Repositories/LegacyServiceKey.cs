using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

/// <summary>
/// A key of the server that an earlier version of WaveMP kept in plain text in a group of server settings.
/// </summary>
/// <param name="SettingsKey">Key of the group of settings, e.g. <c>artist-pictures</c>.</param>
/// <param name="Property">Name of the property of the JSON document of the group that holds the key.</param>
/// <param name="Service">The service the key belongs to.</param>
public sealed record LegacyServiceKey(string SettingsKey, string Property, ExternalService Service);
