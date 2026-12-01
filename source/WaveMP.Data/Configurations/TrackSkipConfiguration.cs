using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

internal sealed class TrackSkipConfiguration : IEntityTypeConfiguration<TrackSkip>
{
    public void Configure(EntityTypeBuilder<TrackSkip> builder)
    {
        builder.ToTable("track_skips");
        builder.HasKey(skip => skip.Id);

        // Entries are created with an explicit UUIDv7.
        builder.Property(skip => skip.Id).ValueGeneratedNever();

        // The skips of a user per track, as the radio counts them.
        builder.HasIndex(skip => new { skip.UserId, skip.TrackId });

        // Removing a track removes its skips.
        builder.HasIndex(skip => skip.TrackId);

        builder.HasOne(skip => skip.User)
            .WithMany()
            .HasForeignKey(skip => skip.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // The scan deletes tracks with ExecuteDelete; the database removes their skips itself.
        builder.HasOne(skip => skip.Track)
            .WithMany()
            .HasForeignKey(skip => skip.TrackId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
