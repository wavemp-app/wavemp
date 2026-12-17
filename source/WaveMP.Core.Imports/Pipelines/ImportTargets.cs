using WaveMP.Core.Metadata.Tags;
using WaveMP.Core.Organizing.Templates;
using WaveMP.Core.Scanning.Discoveries;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Templates;
using WaveMP.Data.Texts;

namespace WaveMP.Core.Imports.Pipelines;

/// <summary>
/// Where an imported file goes and what it is compared with: its place from the layout template of the organizer
/// and the keys of its artist and title for the search for duplicates, both from its tags. A file without a title tag
/// is named after the file it came in as. Pure.
/// </summary>
public static class ImportTargets
{
    /// <summary>
    /// The values of the layout template from the tags of a file.
    /// </summary>
    /// <param name="tags">The tags of the file.</param>
    /// <param name="fileName">The name the file came in with.</param>
    public static TemplateValues ValuesOf(MediaTags tags, string fileName)
    {
        return new TemplateValues(
            TitleOf(tags, fileName),
            tags.Artist,
            tags.AlbumArtist,
            tags.Album,
            tags.Year,
            tags.TrackNumber,
            tags.DiscNumber,
            tags.Genre,
            tags.IsCompilation);
    }

    /// <summary>
    /// The place of the file in its media source (relative, with <c>/</c>) after the layout template, or <c>null</c>
    /// if it is longer than the scan allows. An invalid template counts as the default one.
    /// </summary>
    /// <param name="layoutTemplate">The layout template of the organizer.</param>
    /// <param name="tags">The tags of the file.</param>
    /// <param name="fileName">The name the file came in with; gives the extension and the fallback base name.</param>
    /// <param name="maxPathBytes">Longest relative path in UTF-8 bytes (the limit of the scan).</param>
    public static string? PathOf(string? layoutTemplate, MediaTags tags, string fileName, int maxPathBytes)
    {
        LayoutTemplate template = LayoutTemplateSyntax.Parse(layoutTemplate).Template
            ?? LayoutTemplateSyntax.Parse(OrganizingSettings.DefaultLayoutTemplate).Template!;
        string extension = MediaKindClassifier.ExtensionOf(fileName);
        RenderedPath rendered = LayoutTemplateRenderer.Render(
            template,
            ValuesOf(tags, fileName),
            maxPathBytes,
            extension,
            MediaKindClassifier.BaseNameOf(fileName));
        return rendered.IsTooLong ? null : rendered.RelativePathOf(extension);
    }

    /// <summary>
    /// The name keys (see <see cref="NameKeys"/>) of the first artist and of the title, or <c>null</c> if either is
    /// unknown.
    /// </summary>
    public static (string Artist, string Title)? KeysOf(MediaTags tags, string fileName)
    {
        string? artist = tags.ArtistValues.FirstOrDefault() ?? tags.Artist;
        return NameKeys.Of(artist) is { Length: > 0 } artistKey
            && NameKeys.Of(TitleOf(tags, fileName)) is { Length: > 0 } titleKey
                ? (artistKey, titleKey)
                : null;
    }

    private static string TitleOf(MediaTags tags, string fileName)
    {
        return string.IsNullOrWhiteSpace(tags.Title) ? MediaKindClassifier.BaseNameOf(fileName) : tags.Title;
    }
}
