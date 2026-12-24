using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

/// <summary>
/// The presets belong to their profile and go with it; the columns are a JSON array of immutable records, only read
/// and written as a whole.
/// </summary>
internal sealed class PlaylistImportPresetConfiguration : IEntityTypeConfiguration<PlaylistImportPreset>
{
    private static readonly JsonSerializerOptions _columnsJsonOptions = new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<PlaylistImportPreset> builder)
    {
        builder.ToTable("playlist_import_presets");
        builder.HasKey(preset => preset.Id);
        builder.Property(preset => preset.Id).ValueGeneratedNever();
        builder.Property(preset => preset.Name).HasMaxLength(PlaylistImportPreset.NameMaxLength);
        builder.Property(preset => preset.Delimiter).HasMaxLength(PlaylistImportPreset.DelimiterMaxLength);

        builder.Property(preset => preset.Columns)
            .HasColumnType("jsonb")
            .HasConversion(
                columns => JsonSerializer.Serialize(columns, _columnsJsonOptions),
                json => JsonSerializer.Deserialize<List<PlaylistImportPresetColumn>>(json, _columnsJsonOptions)
                    ?? new(),
                new ValueComparer<List<PlaylistImportPresetColumn>>(
                    (left, right) => left!.SequenceEqual(right!),
                    columns => columns.Aggregate(0, (hash, column) => HashCode.Combine(hash, column)),
                    columns => columns.ToList()));

        builder.HasIndex(preset => preset.UserId);

        builder.HasOne(preset => preset.User)
            .WithMany()
            .HasForeignKey(preset => preset.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
