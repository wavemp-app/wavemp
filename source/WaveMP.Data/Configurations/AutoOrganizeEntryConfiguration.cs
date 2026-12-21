using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

internal sealed class AutoOrganizeEntryConfiguration : IEntityTypeConfiguration<AutoOrganizeEntry>
{
    public void Configure(EntityTypeBuilder<AutoOrganizeEntry> builder)
    {
        builder.ToTable("auto_organize_queue");
        builder.HasKey(entry => entry.TrackId);
        builder.Property(entry => entry.TrackId).ValueGeneratedNever();
        builder.Property(entry => entry.Trigger)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(entry => entry.WaitReason)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);

        // The worker takes the entries that are due, in that order.
        builder.HasIndex(entry => entry.DueAt);

        // The scan deletes tracks with ExecuteDelete; the database removes their entries itself.
        builder.HasOne(entry => entry.Track)
            .WithMany()
            .HasForeignKey(entry => entry.TrackId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
