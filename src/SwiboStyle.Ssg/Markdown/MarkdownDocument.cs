namespace SwiboStyle.Ssg.Markdown;

/// <summary>
/// A Markdown file converted to HTML, with the path it is served at.
/// </summary>
/// <param name="SourceFile">The source file, relative to the content directory, using <c>/</c> separators.</param>
/// <param name="Path">The path the document is served at.</param>
/// <param name="Title">The text of the first level-one heading, or the file name when there is none.</param>
/// <param name="Html">The document body as HTML. Links to other files are already rewritten to site paths.</param>
public sealed record MarkdownDocument(string SourceFile, SitePath Path, string Title, string Html);
