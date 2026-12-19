using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

internal sealed class TrackDistinctionConfiguration : IEntityTypeConfiguration<TrackDistinction>
{
    public void Configure(EntityTypeBuilder<TrackDistinction> builder)
    {
        builder.ToTable("track_distinctions");
        builder.HasKey(distinction => new { distinction.FirstTrackId, distinction.SecondTrackId });
        builder.Property(distinction => distinction.Origin)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);

        // The pairs of a song are found from either side.
        builder.HasIndex(distinction => distinction.SecondTrackId);

        // The scan deletes tracks with ExecuteDelete; the database removes their pairs itself.
        builder.HasOne(distinction => distinction.FirstTrack)
            .WithMany()
            .HasForeignKey(distinction => distinction.FirstTrackId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(distinction => distinction.SecondTrack)
            .WithMany()
            .HasForeignKey(distinction => distinction.SecondTrackId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
