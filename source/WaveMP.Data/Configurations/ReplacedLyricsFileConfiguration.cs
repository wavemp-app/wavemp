using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

internal sealed class ReplacedLyricsFileConfiguration : IEntityTypeConfiguration<ReplacedLyricsFile>
{
    public void Configure(EntityTypeBuilder<ReplacedLyricsFile> builder)
    {
        builder.ToTable("replaced_lyrics_files");
        builder.HasKey(file => file.Id);

        // Entries are created with an explicit UUIDv7.
        builder.Property(file => file.Id).ValueGeneratedNever();
        builder.Property(file => file.Sha256).HasMaxLength(LibraryColumns.TechnicalMaxLength);

        // Entries made before the origin was stored are copies of lyrics files.
        builder.Property(file => file.Origin)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength)
            .HasDefaultValue(ReplacedLyricsOrigin.File);

        // No foreign key to the media source: the copies stay restorable even while their source is removed.
        // The earlier lyrics files of a folder, as the versions of a song are listed.
        builder.HasIndex(file => new { file.SourceId, file.DirectoryPath });
    }
}
