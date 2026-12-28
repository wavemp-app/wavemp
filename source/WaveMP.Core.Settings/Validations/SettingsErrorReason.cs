namespace WaveMP.Core.Settings.Validations;

/// <summary>
/// Why a value of a setting was rejected.
/// </summary>
public enum SettingsErrorReason
{
    /// <summary>
    /// A number outside the allowed range.
    /// </summary>
    OutOfRange,

    /// <summary>
    /// An entry of a list has an invalid form.
    /// </summary>
    Invalid,

    /// <summary>
    /// An extension is in more than one list, or is the extension of lyrics files (<c>lrc</c>).
    /// </summary>
    Overlap,

    /// <summary>
    /// A list has too many entries.
    /// </summary>
    TooMany,

    /// <summary>
    /// A list or text must not be empty (audio and video extensions together, the layout template).
    /// </summary>
    Empty,

    /// <summary>
    /// A text is longer than allowed.
    /// </summary>
    TooLong,

    /// <summary>
    /// A text contains whitespace (a space, a tab, a line break, a no-break space, a line or paragraph separator)
    /// where none is allowed, e.g. an address template.
    /// </summary>
    Whitespace,

    /// <summary>
    /// A text contains control or format characters (e.g. a null character, DEL, a zero width space or a soft
    /// hyphen) where none is allowed.
    /// </summary>
    ControlCharacters,

    /// <summary>
    /// An address template lacks the placeholder of the search terms.
    /// </summary>
    QueryMissing,

    /// <summary>
    /// The placeholder of the search terms lies in the user, host or port of an address template, or the address
    /// has no path, query or fragment after its host for it.
    /// </summary>
    QueryInHost,
}
