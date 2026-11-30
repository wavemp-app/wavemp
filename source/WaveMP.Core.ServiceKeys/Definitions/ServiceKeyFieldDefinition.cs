using System.Text.RegularExpressions;

namespace WaveMP.Core.ServiceKeys.Definitions;

/// <summary>
/// A value of the keys of a service and the rules it must follow.
/// </summary>
/// <param name="Field">The value.</param>
/// <param name="Pattern">The format of a valid value, after surrounding white space was removed.</param>
/// <param name="MaxLength">Longest valid value.</param>
/// <param name="EnvironmentVariable">Environment variable that sets the value instead of the settings, or
/// <c>null</c>.</param>
public sealed record ServiceKeyFieldDefinition(
    ServiceKeyField Field,
    Regex Pattern,
    int MaxLength,
    string? EnvironmentVariable = null);
