namespace WaveMP.Data.Entities;

/// <summary>
/// The keys of an external service, either of the whole server (<see cref="UserId"/> <c>null</c>) or of one profile.
/// At most one row per owner and service; the keys of a profile are removed with it. The values are stored encrypted
/// with ASP.NET Core Data Protection (keys in the data folder) and never in plain text.
/// </summary>
public class ServiceKey
{
    public Guid Id { get; set; }

    /// <summary>
    /// The profile the keys belong to; <c>null</c> for keys of the whole server.
    /// </summary>
    public Guid? UserId { get; set; }

    public User? User { get; set; }

    public required ExternalService Service { get; set; }

    /// <summary>
    /// All values of the keys (e.g. API key and shared secret) as one encrypted document.
    /// </summary>
    public required string ProtectedValues { get; set; }

    /// <summary>
    /// When the values were saved the last time.
    /// </summary>
    public required DateTimeOffset UpdatedAt { get; set; }

    /// <summary>
    /// The answer of the service to the last test of these values; <c>null</c> while they were not tested.
    /// </summary>
    public ServiceKeyTestResult? TestResult { get; set; }

    /// <summary>
    /// When these values were tested the last time; <c>null</c> while they were not tested.
    /// </summary>
    public DateTimeOffset? TestedAt { get; set; }
}
