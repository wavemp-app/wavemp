using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

internal sealed class TrashedFileConfiguration : IEntityTypeConfiguration<TrashedFile>
{
    public void Configure(EntityTypeBuilder<TrashedFile> builder)
    {
        builder.ToTable("trashed_files");
        builder.HasKey(file => file.Id);

        // Entries are created with an explicit UUIDv7.
        builder.Property(file => file.Id).ValueGeneratedNever();
        builder.Property(file => file.Reason)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);

        // No foreign key to the media source: the files stay in the trash folder while their source is removed.
        // Every file of the trash folder has at most one entry.
        builder.HasIndex(file => new { file.SourceId, file.TrashPath }).IsUnique();

        // The list of the trash, newest first, and the search for files whose time ran out.
        builder.HasIndex(file => file.TrashedAt);
    }
}
