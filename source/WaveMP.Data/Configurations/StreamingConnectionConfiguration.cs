using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

/// <summary>
/// One row per profile and service; the encrypted credentials are text without a length limit.
/// </summary>
internal sealed class StreamingConnectionConfiguration : IEntityTypeConfiguration<StreamingConnection>
{
    public void Configure(EntityTypeBuilder<StreamingConnection> builder)
    {
        builder.ToTable("streaming_connections");
        builder.HasKey(connection => connection.Id);

        // Connections are created with an explicit UUIDv7.
        builder.Property(connection => connection.Id).ValueGeneratedNever();

        builder.Property(connection => connection.Service)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(connection => connection.Status)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(connection => connection.AccountName).HasMaxLength(LibraryColumns.TextMaxLength);

        builder.HasIndex(connection => new { connection.UserId, connection.Service }).IsUnique();

        builder.HasOne(connection => connection.User)
            .WithMany()
            .HasForeignKey(connection => connection.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
