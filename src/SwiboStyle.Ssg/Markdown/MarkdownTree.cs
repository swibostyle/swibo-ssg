using System.Collections.Concurrent;
using Markdig;
using Markdig.Extensions.AutoIdentifiers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace SwiboStyle.Ssg.Markdown;

/// <summary>
/// Turns a directory of Markdown files into documents, using the layout that code hosting sites already render:
/// <c>README.md</c> is the page of its directory, and links between files are written as relative file paths.
/// </summary>
public static class MarkdownTree
{
    private const string MarkdownExtension = ".md";
    private static readonly string[] DirectoryIndexNames = ["README", "index"];

    private static readonly ConcurrentDictionary<MarkdownOptions, MarkdownPipeline> Pipelines = new();

    /// <summary>
    /// Loads every Markdown file under <paramref name="contentDirectory"/>, in ordinal order of source path.
    /// Files with a name that is never served (see <see cref="RefusedPaths"/>) are left out.
    /// </summary>
    public static IReadOnlyList<MarkdownDocument> Load(string contentDirectory)
        => Load(contentDirectory, MarkdownOptions.Default);

    /// <summary>
    /// Loads every Markdown file under <paramref name="contentDirectory"/>, in ordinal order of source path,
    /// reading the notations that <paramref name="options"/> turns on.
    /// Files with a name that is never served (see <see cref="RefusedPaths"/>) are left out.
    /// </summary>
    public static IReadOnlyList<MarkdownDocument> Load(string contentDirectory, MarkdownOptions options)
    {
        ArgumentException.ThrowIfNullOrEmpty(contentDirectory);
        ArgumentNullException.ThrowIfNull(options);

        var sourceFiles = Directory
            .EnumerateFiles(contentDirectory, "*", SearchOption.AllDirectories)
            .Where(IsMarkdownFile)
            .Select(file => System.IO.Path.GetRelativePath(contentDirectory, file).Replace(System.IO.Path.DirectorySeparatorChar, '/'))
            .Where(sourceFile => !RefusedPaths.IsRefused(sourceFile))
            .Order(StringComparer.Ordinal)
            .ToList();

        return sourceFiles
            .Select(sourceFile => Convert(sourceFile, File.ReadAllText(System.IO.Path.Combine(contentDirectory, sourceFile)), options))
            .ToList();
    }

    /// <summary>Whether a file is treated as Markdown, judged by its extension without regard to case.</summary>
    public static bool IsMarkdownFile(string file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return file.EndsWith(MarkdownExtension, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Converts one Markdown file.</summary>
    /// <param name="sourceFile">The file's path relative to the content directory, using <c>/</c> separators.</param>
    /// <param name="markdown">The file's text.</param>
    public static MarkdownDocument Convert(string sourceFile, string markdown)
        => Convert(sourceFile, markdown, MarkdownOptions.Default);

    /// <summary>Converts one Markdown file, reading the notations that <paramref name="options"/> turns on.</summary>
    /// <param name="sourceFile">The file's path relative to the content directory, using <c>/</c> separators.</param>
    /// <param name="markdown">The file's text.</param>
    /// <param name="options">The notations to read in addition to Markdown.</param>
    public static MarkdownDocument Convert(string sourceFile, string markdown, MarkdownOptions options)
    {
        ArgumentException.ThrowIfNullOrEmpty(sourceFile);
        ArgumentNullException.ThrowIfNull(markdown);
        ArgumentNullException.ThrowIfNull(options);

        var pipeline = Pipelines.GetOrAdd(options, CreatePipeline);
        var (metadata, body) = MarkdownMetadata.Split(sourceFile, markdown);
        var document = Parse(body, pipeline);
        foreach (var link in document.Descendants<LinkInline>())
        {
            if (link.Url is { } url)
            {
                link.Url = RewriteLink(sourceFile, url);
            }
        }

        var title = metadata.GetString("title") is { Length: > 0 } written
            ? written
            : document.Descendants<HeadingBlock>().FirstOrDefault(heading => heading.Level == 1) is { Inline: { } inline }
                ? PlainText(inline)
                : System.IO.Path.GetFileNameWithoutExtension(sourceFile);

        return new MarkdownDocument(sourceFile, SitePathFor(sourceFile), title, document.ToHtml(pipeline)) { Metadata = metadata };
    }

    /// <summary>
    /// Converts Markdown that is not a file of its own, such as the text inside a component. Links are left as written.
    /// </summary>
    internal static string ToHtml(string markdown, MarkdownOptions options)
    {
        var pipeline = Pipelines.GetOrAdd(options, CreatePipeline);
        return Parse(markdown, pipeline).ToHtml(pipeline);
    }

    private static Markdig.Syntax.MarkdownDocument Parse(string markdown, MarkdownPipeline pipeline)
    {
        var document = Markdig.Markdown.Parse(markdown, pipeline);
        foreach (var lineBreak in document.Descendants<LineBreakInline>().Where(JoinsUnspacedText).ToList())
        {
            lineBreak.Remove();
        }

        return document;
    }

    /// <summary>The path a Markdown file is served at.</summary>
    /// <param name="sourceFile">The file's path relative to the content directory, using <c>/</c> separators.</param>
    public static SitePath SitePathFor(string sourceFile)
    {
        ArgumentException.ThrowIfNullOrEmpty(sourceFile);

        var withoutExtension = sourceFile[..^MarkdownExtension.Length];
        var lastSlash = withoutExtension.LastIndexOf('/');
        var directory = lastSlash < 0 ? "" : withoutExtension[..(lastSlash + 1)];
        var name = withoutExtension[(lastSlash + 1)..];
        return DirectoryIndexNames.Contains(name, StringComparer.OrdinalIgnoreCase)
            ? SitePath.Parse("/" + directory)
            : SitePath.Parse("/" + directory + name + "/");
    }

    /// <summary>
    /// Rewrites a link found in <paramref name="sourceFile"/> so that it works from the page's site path.
    /// Relative links become absolute site paths, and links to Markdown files point to their pages.
    /// Links that leave the content directory, absolute links, and fragment-only links are returned unchanged.
    /// </summary>
    public static string RewriteLink(string sourceFile, string url)
    {
        ArgumentException.ThrowIfNullOrEmpty(sourceFile);
        ArgumentNullException.ThrowIfNull(url);

        if (url.Length == 0 || url[0] is '/' or '#' or '?' || HasScheme(url))
        {
            return url;
        }

        var suffixStart = url.IndexOfAny(['?', '#']);
        var relativeTarget = suffixStart < 0 ? url : url[..suffixStart];
        var suffix = suffixStart < 0 ? "" : url[suffixStart..];

        var segments = new List<string>(sourceFile.Split('/')[..^1]);
        foreach (var segment in relativeTarget.Split('/'))
        {
            switch (segment)
            {
                case "" or ".":
                    break;
                case "..":
                    if (segments.Count == 0)
                    {
                        return url;
                    }

                    segments.RemoveAt(segments.Count - 1);
                    break;
                default:
                    segments.Add(segment);
                    break;
            }
        }

        var target = string.Join('/', segments);
        if (IsMarkdownFile(target))
        {
            return SitePathFor(target).Value + suffix;
        }

        var isDirectory = relativeTarget.EndsWith('/') && target.Length > 0;
        return "/" + target + (isDirectory ? "/" : "") + suffix;
    }

    /// <summary>
    /// Whether a line break inside a paragraph sits between two characters of a script written without spaces
    /// between words, such as Japanese. Rendering such a break as a space would put a gap in the middle of a sentence.
    /// </summary>
    private static bool JoinsUnspacedText(LineBreakInline lineBreak)
        => !lineBreak.IsHard
            && lineBreak.PreviousSibling switch
            {
                LiteralInline { Content: { Length: > 0 } before } => IsUnspacedScript(before.Text[before.End]),
                RubyInline => true,
                _ => false,
            }
            && lineBreak.NextSibling switch
            {
                LiteralInline { Content: { Length: > 0 } after } => IsUnspacedScript(after.Text[after.Start]),
                RubyInline => true,
                _ => false,
            };

    private static MarkdownPipeline CreatePipeline(MarkdownOptions options)
    {
        var builder = new MarkdownPipelineBuilder()
            .UsePipeTables()
            .UseGenericAttributes()
            .UseAutoIdentifiers(AutoIdentifierOptions.GitHub);
        if (options.HardLineBreaks)
        {
            builder.UseSoftlineBreakAsHardlineBreak();
        }

        if (options.Ruby || options.DoubleBracketEmphasis)
        {
            builder.Extensions.AddIfNotAlready(new BracketNotation(options));
        }

        return builder.Build();
    }

    private static bool IsUnspacedScript(char character)
        => character is (>= '\u3000' and <= '\u30FF')
            or (>= '\u3400' and <= '\u9FFF')
            or (>= '\uF900' and <= '\uFAFF')
            or (>= '\uFF00' and <= '\uFFEF');

    private static bool HasScheme(string url)
    {
        var colon = url.IndexOf(':');
        return colon > 0 && url.AsSpan(0, colon).IndexOfAny('/', '?', '#') < 0;
    }

    private static string PlainText(ContainerInline inline)
        => string.Concat(inline.Descendants().Select(descendant => descendant switch
        {
            LiteralInline literal => literal.Content.ToString(),
            CodeInline code => code.Content,
            RubyInline ruby => ruby.BaseText,
            _ => "",
        }));
}
