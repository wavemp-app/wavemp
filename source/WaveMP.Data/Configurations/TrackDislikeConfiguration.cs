using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

internal sealed class TrackDislikeConfiguration : IEntityTypeConfiguration<TrackDislike>
{
    public void Configure(EntityTypeBuilder<TrackDislike> builder)
    {
        // A track without thumbs down has no row.
        builder.ToTable("track_dislikes");
        builder.HasKey(dislike => new { dislike.UserId, dislike.TrackId });

        // Removing a track removes its thumbs down.
        builder.HasIndex(dislike => dislike.TrackId);

        builder.HasOne(dislike => dislike.User)
            .WithMany()
            .HasForeignKey(dislike => dislike.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // The scan deletes tracks with ExecuteDelete; the database removes their thumbs down itself.
        builder.HasOne(dislike => dislike.Track)
            .WithMany()
            .HasForeignKey(dislike => dislike.TrackId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
