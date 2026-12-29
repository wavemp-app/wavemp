using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

/// <summary>
/// The kept answers of the lookup of genres by their key; the names are a text array.
/// </summary>
internal sealed class OnlineGenreCacheEntryConfiguration : IEntityTypeConfiguration<OnlineGenreCacheEntry>
{
    public void Configure(EntityTypeBuilder<OnlineGenreCacheEntry> builder)
    {
        builder.ToTable("online_genre_cache");
        builder.HasKey(entry => entry.Key);
        builder.Property(entry => entry.Key).HasMaxLength(OnlineGenreCacheEntry.KeyMaxLength);
    }
}
