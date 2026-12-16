using SwiboStyle.Ssg.Markdown;

namespace SwiboStyle.Ssg.Docs;

/// <summary>
/// One line of the document list shown on every page.
/// </summary>
/// <param name="Path">The site path of the document.</param>
/// <param name="Title">The document title.</param>
/// <param name="Depth">How deep the document sits below the top page, used for indentation.</param>
public sealed record NavigationEntry(string Path, string Title, int Depth)
{
    /// <summary>Builds the list from all documents, placing each directory's own page before the pages under it.</summary>
    public static IReadOnlyList<NavigationEntry> From(IEnumerable<MarkdownDocument> documents)
        => documents
            .OrderBy(document => document.Path.Value, StringComparer.Ordinal)
            .Select(document => new NavigationEntry(
                document.Path.Value,
                document.Title,
                document.Path.Value.Count(character => character == '/') - 1))
            .ToList();
}
