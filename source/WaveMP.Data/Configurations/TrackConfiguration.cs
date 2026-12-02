using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;
using WaveMP.Data.Texts;

namespace WaveMP.Data.Configurations;

internal sealed class TrackConfiguration : IEntityTypeConfiguration<Track>
{
    /// <summary>
    /// Trigram index of the title for the fault-tolerant search (pg_trgm).
    /// </summary>
    public const string TitleTrigramIndex = "ix_tracks_title_trgm";

    /// <summary>
    /// Trigram index of the search key (see <see cref="Texts.SearchKeys"/>) for the fault-tolerant search (pg_trgm).
    /// </summary>
    public const string SearchKeyTrigramIndex = "ix_tracks_search_key_trgm";

    public void Configure(EntityTypeBuilder<Track> builder)
    {
        builder.ToTable("tracks");
        builder.HasKey(track => track.Id);

        builder.Property(track => track.Id).ValueGeneratedNever();
        builder.Property(track => track.Title).HasMaxLength(LibraryColumns.TextMaxLength);
        builder.Property(track => track.SearchKey).HasMaxLength(SearchKeys.MaxLength);
        builder.Property(track => track.NormalizedTitle)
            .HasMaxLength(LibraryColumns.TextMaxLength)
            .HasDefaultValue(string.Empty);
        builder.Property(track => track.SortGroup).HasMaxLength(SortGroups.MaxLength).HasDefaultValue(SortGroups.Other);
        builder.Property(track => track.MetadataSource)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(track => track.CoverPriority)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);

        // One track per base name and folder of a source, without regard to the case of the base name.
        builder.HasIndex(track => new { track.SourceId, track.DirectoryPath, track.NormalizedBaseName }).IsUnique();
        builder.HasIndex(track => track.FirstSeenAt);

        // The review inbox counts and lists the unreviewed tracks (reviewed_at IS NULL).
        builder.HasIndex(track => track.ReviewedAt);
        builder.HasIndex(track => track.Title)
            .HasDatabaseName(TitleTrigramIndex)
            .HasMethod(LibraryColumns.TrigramIndexMethod)
            .HasOperators(LibraryColumns.TrigramOperators);
        builder.HasIndex(track => track.SearchKey)
            .HasDatabaseName(SearchKeyTrigramIndex)
            .HasMethod(LibraryColumns.TrigramIndexMethod)
            .HasOperators(LibraryColumns.TrigramOperators);

        // A removed source takes its tracks with it.
        builder.HasOne(track => track.Source)
            .WithMany()
            .HasForeignKey(track => track.SourceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(track => track.Artist)
            .WithMany()
            .HasForeignKey(track => track.ArtistId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(track => track.Album)
            .WithMany(album => album.Tracks)
            .HasForeignKey(track => track.AlbumId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(track => track.Genre)
            .WithMany()
            .HasForeignKey(track => track.GenreId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(track => track.Mood)
            .WithMany()
            .HasForeignKey(track => track.MoodId)
            .OnDelete(DeleteBehavior.SetNull);

        // A deleted profile leaves its reviews with the time but without the profile.
        builder.HasOne(track => track.ReviewedBy)
            .WithMany()
            .HasForeignKey(track => track.ReviewedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
