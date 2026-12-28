namespace WaveMP.Core.Settings.Validations;

/// <summary>
/// The fields of <see cref="Groups.SearchServiceSettings"/>, to name the field of a validation error: the list itself
/// or a field of one of its entries.
/// </summary>
public enum SearchServiceSettingsField
{
    Services,
    Service,
    Name,
    UrlTemplate,
}
