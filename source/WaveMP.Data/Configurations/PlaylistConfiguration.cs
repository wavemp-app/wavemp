using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

internal sealed class PlaylistConfiguration : IEntityTypeConfiguration<Playlist>
{
    public const int NameMaxLength = 100;

    /// <summary>
    /// Longest id of a playlist at a streaming service.
    /// </summary>
    public const int SourceIdMaxLength = 255;

    public void Configure(EntityTypeBuilder<Playlist> builder)
    {
        builder.ToTable("playlists");
        builder.HasKey(playlist => playlist.Id);

        // Playlists are created with an explicit UUIDv7.
        builder.Property(playlist => playlist.Id).ValueGeneratedNever();
        builder.Property(playlist => playlist.Name).HasMaxLength(NameMaxLength);
        builder.Property(playlist => playlist.NormalizedName).HasMaxLength(NameMaxLength);

        builder.Property(playlist => playlist.Source)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(playlist => playlist.SourceId).HasMaxLength(SourceIdMaxLength);

        // One playlist per user and playlist of a streaming service; another import of it updates that playlist.
        builder.HasIndex(playlist => new { playlist.UserId, playlist.Source, playlist.SourceId })
            .IsUnique()
            .HasFilter("source IS NOT NULL");

        // The playlists of a user by name.
        builder.HasIndex(playlist => new { playlist.UserId, playlist.NormalizedName, playlist.Id });

        builder.HasOne(playlist => playlist.User)
            .WithMany()
            .HasForeignKey(playlist => playlist.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(playlist => playlist.Entries)
            .WithOne(entry => entry.Playlist)
            .HasForeignKey(entry => entry.PlaylistId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
