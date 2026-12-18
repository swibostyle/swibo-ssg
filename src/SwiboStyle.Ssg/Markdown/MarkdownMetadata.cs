using System.Globalization;
using System.Text;

namespace SwiboStyle.Ssg.Markdown;

/// <summary>
/// What a Markdown file says about itself in the block between two <c>---</c> lines at its top (its front matter).
/// </summary>
/// <remarks>
/// The block is read as a small subset of YAML: one <c>key: value</c> on a line, where the value is plain text, a quoted string,
/// a list in brackets (<c>[a, b]</c>), or a list of <c>- item</c> lines below a key without a value.
/// Anything else (nested keys, text that continues on the next line) is refused with the file and line,
/// rather than read as something the author did not mean. Keys are told apart by case.
/// </remarks>
public sealed class MarkdownMetadata
{
    private const string Fence = "---";

    private readonly Dictionary<string, IReadOnlyList<string>> _values;

    private MarkdownMetadata(Dictionary<string, IReadOnlyList<string>> values, IReadOnlyList<string> keys)
    {
        _values = values;
        Keys = keys;
    }

    /// <summary>The metadata of a file without front matter.</summary>
    public static MarkdownMetadata Empty { get; } = new([], []);

    /// <summary>The keys, in the order the file writes them.</summary>
    public IReadOnlyList<string> Keys { get; }

    /// <summary>Whether the file writes <paramref name="key"/>, with or without a value.</summary>
    public bool Contains(string key) => _values.ContainsKey(key);

    /// <summary>The value of <paramref name="key"/> as text, or <see langword="null"/> when the file does not write it. A list is joined with spaces.</summary>
    public string? GetString(string key)
        => _values.TryGetValue(key, out var values) ? string.Join(' ', values) : null;

    /// <summary>The value of <paramref name="key"/> as a list. A single value is a list of one; a key that is not written is an empty list.</summary>
    public IReadOnlyList<string> GetList(string key)
        => _values.TryGetValue(key, out var values) ? values : [];

    /// <summary>Whether the value of <paramref name="key"/> is <c>true</c>. A key that is not written gives <paramref name="fallback"/>.</summary>
    /// <exception cref="FormatException">The value is neither <c>true</c> nor <c>false</c>.</exception>
    public bool GetBoolean(string key, bool fallback = false)
        => GetString(key) switch
        {
            null => fallback,
            "true" => true,
            "false" => false,
            var other => throw new FormatException($"The front matter value '{key}: {other}' is neither true nor false."),
        };

    /// <summary>The value of <paramref name="key"/> as a whole number, or <see langword="null"/> when the file does not write it.</summary>
    /// <exception cref="FormatException">The value is not a whole number.</exception>
    public int? GetInteger(string key)
        => GetString(key) switch
        {
            null => null,
            var text when int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) => number,
            var other => throw new FormatException($"The front matter value '{key}: {other}' is not a whole number."),
        };

    /// <summary>Separates the front matter of a Markdown file from its body.</summary>
    /// <param name="sourceFile">How to name the file in an error.</param>
    /// <param name="markdown">The text of the file.</param>
    /// <returns>The metadata, and the text after the front matter. A file that does not start with <c>---</c> has no front matter.</returns>
    /// <exception cref="FormatException">The front matter is not closed, or a line of it is not understood.</exception>
    public static (MarkdownMetadata Metadata, string Body) Split(string sourceFile, string markdown)
    {
        ArgumentNullException.ThrowIfNull(sourceFile);
        ArgumentNullException.ThrowIfNull(markdown);

        var text = markdown.Length > 0 && markdown[0] == '\uFEFF' ? markdown[1..] : markdown;
        var reader = new StringReader(text);
        if (reader.ReadLine()?.TrimEnd() != Fence)
        {
            return (Empty, markdown);
        }

        var values = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var keys = new List<string>();
        List<string>? openList = null;
        var lineNumber = 1;
        while (reader.ReadLine() is { } line)
        {
            lineNumber++;
            var content = line.Trim();
            if (content is Fence or "...")
            {
                return (new(values, keys), reader.ReadToEnd());
            }

            if (content.Length == 0 || content[0] == '#')
            {
                continue;
            }

            if (content[0] == '-' && (content.Length == 1 || content[1] == ' '))
            {
                if (openList is null)
                {
                    throw Refuse(sourceFile, lineNumber, "a list item has to follow a key without a value");
                }

                openList.Add(Scalar(content[1..].Trim(), sourceFile, lineNumber));
                continue;
            }

            if (char.IsWhiteSpace(line[0]))
            {
                throw Refuse(sourceFile, lineNumber, "nested keys and values that continue on the next line are not supported");
            }

            var colon = content.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0 || (colon + 1 < content.Length && content[colon + 1] != ' '))
            {
                throw Refuse(sourceFile, lineNumber, "expected 'key: value'");
            }

            var key = content[..colon].TrimEnd();
            if (values.ContainsKey(key))
            {
                throw Refuse(sourceFile, lineNumber, $"the key '{key}' is written twice");
            }

            var value = content[(colon + 1)..].Trim();
            openList = null;
            keys.Add(key);
            if (value.Length == 0)
            {
                openList = [];
                values[key] = openList;
            }
            else if (value[0] == '[')
            {
                values[key] = FlowList(value, sourceFile, lineNumber);
            }
            else
            {
                values[key] = [Scalar(value, sourceFile, lineNumber)];
            }
        }

        throw Refuse(sourceFile, lineNumber, "the front matter is not closed with a '---' line");
    }

    private static List<string> FlowList(string value, string sourceFile, int lineNumber)
    {
        if (value[^1] != ']')
        {
            throw Refuse(sourceFile, lineNumber, "a list in brackets has to end on the same line");
        }

        var items = new List<string>();
        var item = new StringBuilder();
        var quote = '\0';
        var inner = value.AsSpan(1, value.Length - 2);
        for (var index = 0; index < inner.Length; index++)
        {
            var character = inner[index];
            if (quote != '\0')
            {
                item.Append(character);
                var escapes = quote == '\'' ? character == '\'' : character == '\\';
                if (escapes && index + 1 < inner.Length && (quote == '"' || inner[index + 1] == '\''))
                {
                    item.Append(inner[++index]);
                }
                else if (character == quote)
                {
                    quote = '\0';
                }
            }
            else if (character == ',')
            {
                items.Add(Scalar(item.ToString().Trim(), sourceFile, lineNumber));
                item.Clear();
            }
            else
            {
                var opensQuote = character is '\'' or '"' && item.ToString().AsSpan().Trim().IsEmpty;
                item.Append(character);
                quote = opensQuote ? character : '\0';
            }
        }

        if (item.ToString().Trim() is { Length: > 0 } last)
        {
            items.Add(Scalar(last, sourceFile, lineNumber));
        }

        return items;
    }

    private static string Scalar(string value, string sourceFile, int lineNumber)
    {
        if (value.Length == 0)
        {
            return value;
        }

        if (value[0] is '\'' or '"')
        {
            var quote = value[0];
            if (value.Length < 2 || value[^1] != quote)
            {
                throw Refuse(sourceFile, lineNumber, "a quoted value has to end on the same line");
            }

            var inner = value[1..^1];
            return quote == '\''
                ? inner.Replace("''", "'", StringComparison.Ordinal)
                : inner.Replace("\\\"", "\"", StringComparison.Ordinal).Replace("\\\\", "\\", StringComparison.Ordinal);
        }

        if (value[0] is '{' or '|' or '>' or '&' or '*' or '!')
        {
            throw Refuse(sourceFile, lineNumber, $"a value starting with '{value[0]}' is not supported; put it in quotes if it is text");
        }

        var comment = value.IndexOf(" #", StringComparison.Ordinal);
        return comment < 0 ? value : value[..comment].TrimEnd();
    }

    private static FormatException Refuse(string sourceFile, int lineNumber, string reason)
        => new($"{sourceFile}({lineNumber}): the front matter is not understood: {reason}.");
}
