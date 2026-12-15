using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Configurations;

internal sealed class DeviceConfiguration : IEntityTypeConfiguration<Device>
{
    public const string ThemeCheckConstraint = "ck_devices_theme";

    public void Configure(EntityTypeBuilder<Device> builder)
    {
        // Raw SQL registers devices, so it names the columns itself. A device has its own theme with an appearance,
        // or neither.
        builder.ToTable("devices", table => table.HasCheckConstraint(
            ThemeCheckConstraint,
            "(theme_id IS NULL) = (theme_appearance IS NULL)"));
        builder.HasKey(device => new { device.UserId, device.DeviceId });

        builder.Property(device => device.DeviceId).HasMaxLength(Device.IdMaxLength);
        builder.Property(device => device.ReportedName).HasMaxLength(Device.NameMaxLength);
        builder.Property(device => device.CustomName).HasMaxLength(Device.NameMaxLength);
        builder.Property(device => device.Type)
            .HasConversion<string>()
            .HasMaxLength(LibraryColumns.EnumMaxLength);
        builder.Property(device => device.ThemeId).HasMaxLength(UserSettings.ThemeIdMaxLength);
        builder.Property(device => device.ThemeAppearance)
            .HasConversion<string>()
            .HasMaxLength(UserSettingsConfiguration.ThemeAppearanceMaxLength);

        builder.HasOne(device => device.User)
            .WithMany()
            .HasForeignKey(device => device.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
