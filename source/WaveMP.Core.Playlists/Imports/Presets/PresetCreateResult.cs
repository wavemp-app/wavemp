namespace WaveMP.Core.Playlists.Imports.Presets;

/// <summary>
/// The result of saving a personal preset.
/// </summary>
/// <param name="Status">Whether it was saved.</param>
/// <param name="Preset">The new preset, if <see cref="PresetCreateStatus.Created"/>.</param>
/// <param name="Field">The invalid field of the request (<c>name</c> or <c>columns</c>), if
/// <see cref="PresetCreateStatus.Invalid"/>.</param>
/// <param name="Code">What is wrong with it.</param>
/// <param name="Max">The largest length, for <see cref="PresetValidationCode.MaxLength"/>.</param>
public sealed record PresetCreateResult(
    PresetCreateStatus Status,
    PlaylistImportPreset? Preset = null,
    string? Field = null,
    PresetValidationCode? Code = null,
    int? Max = null)
{
    public const string NameField = "name";

    public const string ColumnsField = "columns";

    public static PresetCreateResult Of(PresetCreateStatus status)
    {
        return new PresetCreateResult(status);
    }

    public static PresetCreateResult Invalid(string field, PresetValidationCode code, int? max = null)
    {
        return new PresetCreateResult(PresetCreateStatus.Invalid, Field: field, Code: code, Max: max);
    }
}
