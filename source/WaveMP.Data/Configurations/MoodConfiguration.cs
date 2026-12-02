using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;
using WaveMP.Data.Texts;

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
        builder.Property(mood => mood.SortGroup).HasMaxLength(SortGroups.MaxLength).HasDefaultValue(SortGroups.Other);

        builder.HasIndex(mood => mood.NormalizedName).IsUnique();
    }
}
