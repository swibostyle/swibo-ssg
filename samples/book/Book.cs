using SwiboStyle.Ssg.Markdown;

namespace SwiboStyle.Ssg.Samples.Book;

/// <summary>What the pages and the package of the sample book share.</summary>
public static class Book
{
    /// <summary>The title of the book.</summary>
    public const string Title = "灯台守の手帖";

    /// <summary>The notations the manuscript uses in addition to Markdown.</summary>
    public static MarkdownOptions Markdown { get; } = new() { Ruby = true, DoubleBracketEmphasis = true };
}
