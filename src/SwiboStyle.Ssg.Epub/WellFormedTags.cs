using System.Text;

namespace SwiboStyle.Ssg.Epub;

/// <summary>
/// Closes what HTML lets a start tag leave open. The renderer writes elements without content as <c>&lt;br&gt;</c>
/// and attributes without a value as <c>hidden</c>, whatever the source says, and XML accepts neither.
/// Everything else has to be well-formed already.
/// </summary>
internal static class WellFormedTags
{
    private static readonly HashSet<string> VoidElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr",
    };

    private static readonly string[] RawTextElements = ["script", "style"];

    /// <summary>Rewrites the start tags of <paramref name="html"/>; the text between them is copied as it is.</summary>
    public static string Close(string html)
    {
        var result = new StringBuilder(html.Length + 64);
        var position = 0;
        while (position < html.Length)
        {
            var open = html.IndexOf('<', position);
            if (open < 0 || open + 1 >= html.Length)
            {
                break;
            }

            result.Append(html, position, open - position);
            position = open;
            if (html.AsSpan(open).StartsWith("<!--", StringComparison.Ordinal))
            {
                position = CopyThrough(html, open, "-->", result);
            }
            else if (char.IsAsciiLetter(html[open + 1]))
            {
                position = CopyStartTag(html, open, result, out var name, out var selfClosed);
                if (!selfClosed && RawTextElements.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    position = CopyThrough(html, position, "</" + name, result);
                }
            }
            else
            {
                result.Append('<');
                position = open + 1;
            }
        }

        return result.Append(html, position, html.Length - position).ToString();
    }

    private static int CopyThrough(string html, int start, string terminator, StringBuilder result)
    {
        var found = html.IndexOf(terminator, start, StringComparison.OrdinalIgnoreCase);
        var end = found < 0 ? html.Length : found + terminator.Length;
        result.Append(html, start, end - start);
        return end;
    }

    private static int CopyStartTag(string html, int open, StringBuilder result, out string name, out bool selfClosed)
    {
        var position = open + 1;
        while (position < html.Length && !char.IsWhiteSpace(html[position]) && html[position] is not ('>' or '/'))
        {
            position++;
        }

        name = html[(open + 1)..position];
        selfClosed = false;
        result.Append('<').Append(name);
        while (position < html.Length)
        {
            var character = html[position];
            if (character == '>')
            {
                selfClosed = selfClosed || VoidElements.Contains(name);
                result.Append(VoidElements.Contains(name) && result[^1] != '/' ? " />" : ">");
                return position + 1;
            }

            if (character == '/' || char.IsWhiteSpace(character))
            {
                selfClosed = character == '/';
                result.Append(character);
                position++;
                continue;
            }

            var nameStart = position;
            while (position < html.Length && !char.IsWhiteSpace(html[position]) && html[position] is not ('=' or '>' or '/'))
            {
                position++;
            }

            result.Append(html, nameStart, position - nameStart);
            selfClosed = false;
            var afterName = SkipWhiteSpace(html, position);
            if (afterName < html.Length && html[afterName] == '=')
            {
                position = SkipWhiteSpace(html, afterName + 1);
                var valueStart = position;
                if (position < html.Length && html[position] is '"' or '\'')
                {
                    var close = html.IndexOf(html[position], position + 1);
                    position = close < 0 ? html.Length : close + 1;
                }

                result.Append('=').Append(html, valueStart, position - valueStart);
            }
            else
            {
                result.Append("=\"\"");
            }
        }

        return position;
    }

    private static int SkipWhiteSpace(string html, int position)
    {
        while (position < html.Length && char.IsWhiteSpace(html[position]))
        {
            position++;
        }

        return position;
    }
}
