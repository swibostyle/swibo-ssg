namespace SwiboStyle.Ssg.Markdown;

/// <summary>
/// A Markdown file converted to HTML, with the path it is served at.
/// </summary>
/// <param name="SourceFile">The source file, relative to the content directory, using <c>/</c> separators.</param>
/// <param name="Path">The path the document is served at.</param>
/// <param name="Title">The <c>title</c> of the front matter; without one, the text of the first level-one heading; without that, the file name.</param>
/// <param name="Html">The document body as HTML. Links to other files are already rewritten to site paths.</param>
public sealed record MarkdownDocument(string SourceFile, SitePath Path, string Title, string Html)
{
    /// <summary>What the file says about itself in its front matter. Empty when it has none.</summary>
    public MarkdownMetadata Metadata { get; init; } = MarkdownMetadata.Empty;
}
