using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

internal sealed class CdRipConfiguration : IEntityTypeConfiguration<CdRip>
{
    /// <summary>
    /// Length of a disc ID of MusicBrainz: 20 bytes of SHA-1 in base64.
    /// </summary>
    public const int DiscIdLength = 28;

    public void Configure(EntityTypeBuilder<CdRip> builder)
    {
        builder.ToTable("cd_rips");
        builder.HasKey(rip => rip.Id);

        // Rips are created with an explicit UUIDv7.
        builder.Property(rip => rip.Id).ValueGeneratedNever();
        builder.Property(rip => rip.DiscId).HasMaxLength(DiscIdLength);
        builder.Property(rip => rip.CdTextAlbumTitle).HasMaxLength(LibraryColumns.TextMaxLength);
        builder.Property(rip => rip.CdTextAlbumPerformer).HasMaxLength(LibraryColumns.TextMaxLength);
        builder.Property(rip => rip.AlbumTitle).HasMaxLength(LibraryColumns.TextMaxLength);
        builder.Property(rip => rip.AlbumArtist).HasMaxLength(LibraryColumns.TextMaxLength);
        builder.Property(rip => rip.Status)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(rip => rip.Stage)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(rip => rip.ErrorCode)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(rip => rip.LookupStatus)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(rip => rip.MetadataSource)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(rip => rip.CoverStatus)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);

        // The rip stays when its profile or its album is deleted; only the reference goes.
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(rip => rip.UserId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<Album>()
            .WithMany()
            .HasForeignKey(rip => rip.AlbumId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasMany(rip => rip.Tracks)
            .WithOne()
            .HasForeignKey(track => track.RipId)
            .OnDelete(DeleteBehavior.Cascade);

        // The queue of the rips (oldest first), the search for stale uploads and old entries, and the list of a
        // profile, newest first.
        builder.HasIndex(rip => new { rip.Status, rip.UpdatedAt });
        builder.HasIndex(rip => new { rip.UserId, rip.CreatedAt });
        builder.HasIndex(rip => rip.CreatedAt);
    }
}
