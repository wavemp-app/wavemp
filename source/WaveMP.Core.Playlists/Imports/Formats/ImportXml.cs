using System.Xml;
using System.Xml.Linq;

namespace WaveMP.Core.Playlists.Imports.Formats;

/// <summary>
/// Reads the XML of imported playlists safely (no DTD, no external entities) and finds elements and attributes
/// without regard to case and namespace, as the players of old wrote them in many spellings.
/// </summary>
internal static class ImportXml
{
    /// <summary>
    /// The document of the text; <c>null</c> if it is no well-formed XML.
    /// </summary>
    public static XDocument? Load(string text)
    {
        XmlReaderSettings settings = new()
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
            IgnoreComments = true,
            MaxCharactersFromEntities = 0,
        };
        try
        {
            using StringReader input = new(text);
            using var reader = XmlReader.Create(input, settings);
            return XDocument.Load(reader);
        }
        catch (XmlException)
        {
            return null;
        }
    }

    /// <summary>
    /// Whether the text starts with an element, after a byte order mark and spaces.
    /// </summary>
    public static bool LooksLikeXml(string text)
    {
        return text.AsSpan().TrimStart(" \t\r\n﻿").StartsWith("<");
    }

    public static bool IsNamed(XElement element, string name)
    {
        return element.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase);
    }

    public static IEnumerable<XElement> Children(XElement element, string name)
    {
        return element.Elements().Where(child => IsNamed(child, name));
    }

    public static XElement? Child(XElement element, string name)
    {
        return Children(element, name).FirstOrDefault();
    }

    /// <summary>
    /// The cleaned text of the first child with the name; <c>null</c> without one.
    /// </summary>
    public static string? ChildText(XElement element, string name)
    {
        return ImportTexts.Clean(Child(element, name)?.Value);
    }

    /// <summary>
    /// The value of the attribute with the name, without regard to case; <c>null</c> without one.
    /// </summary>
    public static string? Attribute(XElement element, string name)
    {
        return element.Attributes()
            .FirstOrDefault(attribute => attribute.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?.Value;
    }

    /// <summary>
    /// The target of the first processing instruction of the document, e.g. <c>wpl</c> for <c>&lt;?wpl
    /// version="1.0"?&gt;</c>; <c>null</c> without one.
    /// </summary>
    public static string? ProcessingInstruction(XDocument document)
    {
        return document.Nodes().OfType<XProcessingInstruction>().FirstOrDefault()?.Target;
    }
}
