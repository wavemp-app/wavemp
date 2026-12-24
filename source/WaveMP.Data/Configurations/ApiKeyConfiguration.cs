using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

/// <summary>
/// The key shares its id with its session and goes with it; the hash of the key is unique, so a key finds at most one
/// row. The permissions are a JSON array of their names.
/// </summary>
internal sealed class ApiKeyConfiguration : IEntityTypeConfiguration<ApiKey>
{
    /// <summary>
    /// The permissions as JSON array of their names, e.g. <c>["ReadLibrary","Upload"]</c>.
    /// </summary>
    private static readonly JsonSerializerOptions _permissionsJsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public void Configure(EntityTypeBuilder<ApiKey> builder)
    {
        builder.ToTable("api_keys");
        builder.HasKey(key => key.Id);

        // The id is the id of the session of the key.
        builder.Property(key => key.Id).ValueGeneratedNever();
        builder.Property(key => key.Name).HasMaxLength(ApiKey.NameMaxLength);
        builder.Property(key => key.Prefix).HasMaxLength(ApiKey.PrefixMaxLength);
        builder.Property(key => key.KeyHash)
            .HasMaxLength(ApiKey.HashLength)
            .IsFixedLength();

        // Only read and written as a whole; the database never looks into it.
        builder.Property(key => key.Permissions)
            .HasColumnType("jsonb")
            .HasConversion(
                permissions => JsonSerializer.Serialize(permissions, _permissionsJsonOptions),
                json => JsonSerializer.Deserialize<List<ApiKeyPermission>>(json, _permissionsJsonOptions) ?? new(),
                new ValueComparer<List<ApiKeyPermission>>(
                    (left, right) => left!.SequenceEqual(right!),
                    permissions => permissions.Aggregate(0, (hash, permission) => HashCode.Combine(hash, permission)),
                    permissions => permissions.ToList()));

        builder.HasIndex(key => key.KeyHash).IsUnique();
        builder.HasIndex(key => key.UserId);

        builder.HasOne(key => key.Session)
            .WithOne(session => session.ApiKey)
            .HasForeignKey<ApiKey>(key => key.Id)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(key => key.User)
            .WithMany()
            .HasForeignKey(key => key.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
