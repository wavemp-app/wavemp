using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

internal sealed class ImportItemConfiguration : IEntityTypeConfiguration<ImportItem>
{
    /// <summary>
    /// Longest name of an imported file, as file systems allow it (255 bytes are at most 255 characters).
    /// </summary>
    public const int FileNameMaxLength = 255;

    /// <summary>
    /// Longest place of an imported file in its media source, also of its place in the import folder.
    /// </summary>
    public const int TargetPathMaxLength = 4096;

    public void Configure(EntityTypeBuilder<ImportItem> builder)
    {
        builder.ToTable("import_items");
        builder.HasKey(item => item.Id);

        // Entries are created with an explicit UUIDv7.
        builder.Property(item => item.Id).ValueGeneratedNever();
        builder.Property(item => item.FileName).HasMaxLength(FileNameMaxLength);
        builder.Property(item => item.TargetPath).HasMaxLength(TargetPathMaxLength);
        builder.Property(item => item.OriginPath).HasMaxLength(TargetPathMaxLength);
        builder.Property(item => item.FailedPath).HasMaxLength(TargetPathMaxLength);
        builder.Property(item => item.Origin)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(item => item.Kind)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(item => item.Status)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(item => item.Stage)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(item => item.ErrorCode)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(item => item.LookupStatus)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);

        // The entry stays when its profile or its song is deleted; only the reference goes.
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(item => item.UserId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<Track>()
            .WithMany()
            .HasForeignKey(item => item.TrackId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<Track>()
            .WithMany()
            .HasForeignKey(item => item.DuplicateTrackId)
            .OnDelete(DeleteBehavior.SetNull);

        // The queue of the pipeline (oldest first) and the search for stale uploads and old entries.
        builder.HasIndex(item => new { item.Status, item.UpdatedAt });

        // The list of the imports of a profile, newest first.
        builder.HasIndex(item => new { item.UserId, item.CreatedAt });
        builder.HasIndex(item => item.CreatedAt);
    }
}
