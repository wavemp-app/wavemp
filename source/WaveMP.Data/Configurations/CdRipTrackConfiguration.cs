using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

internal sealed class CdRipTrackConfiguration : IEntityTypeConfiguration<CdRipTrack>
{
    public void Configure(EntityTypeBuilder<CdRipTrack> builder)
    {
        builder.ToTable("cd_rip_tracks");
        builder.HasKey(track => new { track.RipId, track.Number });
        builder.Property(track => track.Number).ValueGeneratedNever();
        builder.Property(track => track.CdTextTitle).HasMaxLength(LibraryColumns.TextMaxLength);
        builder.Property(track => track.CdTextPerformer).HasMaxLength(LibraryColumns.TextMaxLength);
        builder.Property(track => track.Title).HasMaxLength(LibraryColumns.TextMaxLength);
        builder.Property(track => track.Artist).HasMaxLength(LibraryColumns.TextMaxLength);

        // The track stays when its import is removed from the list; only the reference goes.
        builder.HasOne<ImportItem>()
            .WithMany()
            .HasForeignKey(track => track.ImportId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(track => track.ImportId);
    }
}
