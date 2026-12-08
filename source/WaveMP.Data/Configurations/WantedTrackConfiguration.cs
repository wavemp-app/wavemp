using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

internal sealed class WantedTrackConfiguration : IEntityTypeConfiguration<WantedTrack>
{
    public void Configure(EntityTypeBuilder<WantedTrack> builder)
    {
        builder.ToTable("wanted_tracks");
        builder.HasKey(track => track.Id);

        // Created with an explicit UUIDv7; the track of its file takes over the id.
        builder.Property(track => track.Id).ValueGeneratedNever();
        builder.Property(track => track.Title).HasMaxLength(WantedTrack.TextMaxLength);
        builder.Property(track => track.Artist).HasMaxLength(WantedTrack.TextMaxLength);
        builder.Property(track => track.Album).HasMaxLength(WantedTrack.TextMaxLength);
        builder.Property(track => track.TitleKey).HasMaxLength(WantedTrack.TextMaxLength);
        builder.Property(track => track.ArtistKey).HasMaxLength(WantedTrack.TextMaxLength);

        // Imports and scans find the wanted songs by their normalized title.
        builder.HasIndex(track => track.TitleKey);

        // The list of the admin, newest first.
        builder.HasIndex(track => new { track.CreatedAt, track.Id });

        builder.HasOne(track => track.DeclinedBy)
            .WithMany()
            .HasForeignKey(track => track.DeclinedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
