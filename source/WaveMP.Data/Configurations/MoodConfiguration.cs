using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

internal sealed class MoodConfiguration : IEntityTypeConfiguration<Mood>
{
    public void Configure(EntityTypeBuilder<Mood> builder)
    {
        builder.ToTable("moods");
        builder.HasKey(mood => mood.Id);

        builder.Property(mood => mood.Id).ValueGeneratedNever();
        builder.Property(mood => mood.Name).HasMaxLength(LibraryColumns.MoodMaxLength);
        builder.Property(mood => mood.NormalizedName).HasMaxLength(LibraryColumns.MoodMaxLength);

        builder.HasIndex(mood => mood.NormalizedName).IsUnique();
    }
}
