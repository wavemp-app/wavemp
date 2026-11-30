using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

/// <summary>
/// One row per owner and service: the unique index treats the server (no user) as one owner as well. The encrypted
/// values are text without a length limit.
/// </summary>
internal sealed class ServiceKeyConfiguration : IEntityTypeConfiguration<ServiceKey>
{
    public void Configure(EntityTypeBuilder<ServiceKey> builder)
    {
        builder.ToTable("service_keys");
        builder.HasKey(key => key.Id);

        // Keys are created with an explicit UUIDv7.
        builder.Property(key => key.Id).ValueGeneratedNever();

        builder.Property(key => key.Service)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(key => key.TestResult)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);

        builder.HasIndex(key => new { key.UserId, key.Service })
            .IsUnique()
            .AreNullsDistinct(false);

        builder.HasOne(key => key.User)
            .WithMany()
            .HasForeignKey(key => key.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
