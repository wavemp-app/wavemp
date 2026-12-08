using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

internal sealed class WantedTrackMatchConfiguration : IEntityTypeConfiguration<WantedTrackMatch>
{
    public void Configure(EntityTypeBuilder<WantedTrackMatch> builder)
    {
        builder.ToTable("wanted_track_matches");
        builder.HasKey(match => new { match.WantedTrackId, match.TrackId });

        // Removing a track removes its possible matches; also the list of new songs asks by track.
        builder.HasIndex(match => match.TrackId);

        builder.HasOne(match => match.WantedTrack)
            .WithMany(track => track.Matches)
            .HasForeignKey(match => match.WantedTrackId)
            .OnDelete(DeleteBehavior.Cascade);

        // The scan deletes tracks with ExecuteDelete; the database removes their possible matches itself.
        builder.HasOne(match => match.Track)
            .WithMany()
            .HasForeignKey(match => match.TrackId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
