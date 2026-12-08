using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

internal sealed class PlaylistEntryConfiguration : IEntityTypeConfiguration<PlaylistEntry>
{
    public void Configure(EntityTypeBuilder<PlaylistEntry> builder)
    {
        // An entry refers to a track or to a wanted song, never to both or neither.
        builder.ToTable(
            "playlist_entries",
            table => table.HasCheckConstraint(
                "ck_playlist_entries_track_or_wanted_track",
                "(track_id IS NULL) <> (wanted_track_id IS NULL)"));
        builder.HasKey(entry => entry.Id);

        // Entries are created with an explicit UUIDv7.
        builder.Property(entry => entry.Id).ValueGeneratedNever();

        // The entries of a playlist in their order. Not unique: moving entries shifts the positions of the others one
        // by one, which would collide with a unique index in between.
        builder.HasIndex(entry => new { entry.PlaylistId, entry.Position, entry.Id });

        // Removing a track removes its entries; also the base of filters by track later on.
        builder.HasIndex(entry => entry.TrackId);

        // The entries of a wanted song, which its track takes over.
        builder.HasIndex(entry => entry.WantedTrackId);

        // The scan deletes tracks with ExecuteDelete; the database removes their entries itself.
        builder.HasOne(entry => entry.Track)
            .WithMany()
            .HasForeignKey(entry => entry.TrackId)
            .OnDelete(DeleteBehavior.Cascade);

        // A wanted song is only removed without entries; the database refuses to remove one that still has some.
        builder.HasOne(entry => entry.WantedTrack)
            .WithMany()
            .HasForeignKey(entry => entry.WantedTrackId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
