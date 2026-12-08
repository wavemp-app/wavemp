using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The answer of Spotify to an authorization, as it arrived at the redirect address.
/// </summary>
public sealed class ConnectSpotifyDto
{
    /// <summary>
    /// The value of <c>code</c>.
    /// </summary>
    [Required]
    [StringLength(2048, MinimumLength = 1)]
    public required string Code { get; init; }

    /// <summary>
    /// The value of <c>state</c>, unchanged.
    /// </summary>
    [Required]
    [StringLength(4096, MinimumLength = 1)]
    public required string State { get; init; }
}
