using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

/// <summary>
/// One row per looked up track; enums are stored as their names.
/// </summary>
internal sealed class GenreLookupConfiguration : IEntityTypeConfiguration<GenreLookup>
{
    public void Configure(EntityTypeBuilder<GenreLookup> builder)
    {
        builder.ToTable("genre_lookups");
        builder.HasKey(lookup => lookup.TrackId);

        builder.Property(lookup => lookup.Status)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(lookup => lookup.Source)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(lookup => lookup.Identification)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(lookup => lookup.Genre).HasMaxLength(LibraryColumns.GenreMaxLength);

        // The review inbox filters by proposals.
        builder.HasIndex(lookup => lookup.Status);

        // The scan deletes tracks with ExecuteDelete; the database removes their results itself.
        builder.HasOne(lookup => lookup.Track)
            .WithOne()
            .HasForeignKey<GenreLookup>(lookup => lookup.TrackId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
