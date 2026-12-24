using System.Globalization;
using System.Text;

namespace WaveMP.Core.Playlists.Imports.Tables;

/// <summary>
/// Reads CSV and TSV tables (RFC 4180): fields in double quotes may contain separators, line breaks and doubled quotes;
/// empty lines are left out. The separator (comma, semicolon, tab or pipe) is the one that splits the first lines into
/// the same number of fields, the most of them; the first line is the header if it names a known column (see
/// <see cref="ColumnGuesser"/>) or has a text above a column of numbers. Both can be given instead.
/// </summary>
internal static class DelimitedTableReader
{
    /// <summary>
    /// How much of the start of the text decides the separator.
    /// </summary>
    private const int DetectionLength = 65_536;

    /// <summary>
    /// How many lines decide the separator and the header.
    /// </summary>
    private const int DetectionLines = 20;

    private static readonly TableDelimiter[] _delimiters =
        [TableDelimiter.Comma, TableDelimiter.Semicolon, TableDelimiter.Tab, TableDelimiter.Pipe];

    /// <summary>
    /// The table of the text; <c>null</c> if it has no line with content.
    /// </summary>
    /// <param name="text">The text of the file.</param>
    /// <param name="options">Separator and header, or <c>null</c> to detect them.</param>
    /// <param name="tsvName">Whether the file is named as TSV; the format is TSV then, and for a tab as separator.
    /// </param>
    public static PlaylistTable? Read(string text, TableOptions options, bool tsvName)
    {
        TableDelimiter delimiter = options.Delimiter ?? (tsvName ? TableDelimiter.Tab : DetectDelimiter(text));
        List<List<string>> rows = Rows(text, CharOf(delimiter), int.MaxValue);
        if (rows.Count == 0)
        {
            return null;
        }

        bool hasHeader = options.HasHeader ?? DetectHeader(rows);
        List<string> header = hasHeader ? rows[0] : [];
        List<List<string>> data = hasHeader ? rows[1..] : rows;
        int columnCount = Math.Max(header.Count, data.Count == 0 ? 0 : data.Max(row => row.Count));
        List<IReadOnlyList<IReadOnlyList<string>>> cells = [.. data.Select(row =>
            (IReadOnlyList<IReadOnlyList<string>>)[.. Enumerable.Range(0, columnCount).Select(index =>
                index < row.Count && row[index].Length > 0 ? (IReadOnlyList<string>)[row[index]] : [])])];
        List<TableColumn> columns = [.. Enumerable.Range(0, columnCount).Select(index => new TableColumn(
            (index + 1).ToString(CultureInfo.InvariantCulture),
            index < header.Count ? ImportTexts.Clean(header[index]) : null,
            PlaylistTable.SamplesOf(cells, index)))];
        PlaylistFileFormat format = tsvName || delimiter == TableDelimiter.Tab
            ? PlaylistFileFormat.Tsv
            : PlaylistFileFormat.Csv;
        return new PlaylistTable(format, delimiter, hasHeader, columns, cells);
    }

    public static char CharOf(TableDelimiter delimiter)
    {
        return delimiter switch
        {
            TableDelimiter.Semicolon => ';',
            TableDelimiter.Tab => '\t',
            TableDelimiter.Pipe => '|',
            _ => ',',
        };
    }

    /// <summary>
    /// The separator that splits the first lines most evenly into the most fields; a comma if none splits them.
    /// </summary>
    internal static TableDelimiter DetectDelimiter(string text)
    {
        string start = text.Length > DetectionLength ? text[..DetectionLength] : text;
        TableDelimiter best = TableDelimiter.Comma;
        (bool Even, int Fields) bestScore = (false, 1);
        foreach (TableDelimiter delimiter in _delimiters)
        {
            List<List<string>> rows = Rows(start, CharOf(delimiter), DetectionLines);
            if (rows.Count == 0)
            {
                continue;
            }

            int fields = rows[0].Count;
            bool even = rows.Count > 1 && rows.All(row => row.Count == fields);
            (bool Even, int Fields) score = (even, fields);
            if (fields > 1 && (score.Even && !bestScore.Even
                || score.Even == bestScore.Even && score.Fields > bestScore.Fields))
            {
                best = delimiter;
                bestScore = score;
            }
        }

        return best;
    }

    /// <summary>
    /// Whether the first row names the columns: one of its names is known, or a column has a text in the first row
    /// and numbers below it.
    /// </summary>
    internal static bool DetectHeader(List<List<string>> rows)
    {
        List<string> first = rows[0];
        if (first.Any(ColumnGuesser.IsKnownName))
        {
            return true;
        }

        List<List<string>> next = [.. rows.Skip(1).Take(DetectionLines)];
        for (int index = 0; index < first.Count; index++)
        {
            int column = index;
            List<string> below = [.. next
                .Select(row => column < row.Count ? row[column].Trim() : string.Empty)
                .Where(value => value.Length > 0)];
            if (first[column].Trim().Length > 0
                && !IsNumeric(first[column])
                && below.Count > 0
                && below.All(IsNumeric))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The rows of the text, at most <paramref name="maxRows"/>.
    /// </summary>
    internal static List<List<string>> Rows(string text, char separator, int maxRows)
    {
        List<List<string>> rows = [];
        List<string> row = [];
        StringBuilder field = new();
        bool quoted = false;
        for (int index = 0; index < text.Length && rows.Count < maxRows; index++)
        {
            char character = text[index];
            if (quoted)
            {
                if (character == '"' && index + 1 < text.Length && text[index + 1] == '"')
                {
                    field.Append('"');
                    index++;
                }
                else if (character == '"')
                {
                    quoted = false;
                }
                else
                {
                    field.Append(character);
                }
            }
            else if (character == '"' && field.Length == 0)
            {
                quoted = true;
            }
            else if (character == separator)
            {
                row.Add(field.ToString());
                field.Clear();
            }
            else if (character is '\r' or '\n')
            {
                if (character == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
                {
                    index++;
                }

                EndRow();
            }
            else
            {
                field.Append(character);
            }
        }

        if (rows.Count < maxRows)
        {
            EndRow();
        }

        return rows;

        void EndRow()
        {
            row.Add(field.ToString());
            field.Clear();
            if (row.Any(value => value.Trim().Length > 0))
            {
                rows.Add(row);
            }

            row = [];
        }
    }

    private static bool IsNumeric(string value)
    {
        string text = value.Trim();
        return text.Length > 0 && (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _)
            || TableValues.Duration(text, false) is not null && text.Contains(':', StringComparison.Ordinal));
    }
}
