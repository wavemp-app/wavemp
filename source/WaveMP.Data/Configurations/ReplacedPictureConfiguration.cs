using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

internal sealed class ReplacedPictureConfiguration : IEntityTypeConfiguration<ReplacedPicture>
{
    public void Configure(EntityTypeBuilder<ReplacedPicture> builder)
    {
        builder.ToTable("replaced_pictures");
        builder.HasKey(picture => picture.Id);

        // Entries are created with an explicit UUIDv7.
        builder.Property(picture => picture.Id).ValueGeneratedNever();
        builder.Property(picture => picture.Sha256).HasMaxLength(LibraryColumns.TechnicalMaxLength);

        // No foreign key to the media source: the copies stay restorable even while their source is removed.
        // The earlier pictures of a folder, as the versions of an album, a song or an artist are listed.
        builder.HasIndex(picture => new { picture.SourceId, picture.DirectoryPath });
    }
}
