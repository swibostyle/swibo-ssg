using SwiboStyle.Ssg.Markdown;

namespace SwiboStyle.Ssg.Samples.Book;

/// <summary>What the pages and the package of the sample book share.</summary>
public static class Book
{
    /// <summary>The title of the book.</summary>
    public const string Title = "灯台守の手帖";

    /// <summary>
    /// What is being made: <c>print</c> when the project is built with the configuration <c>Print</c>
    /// (<c>dotnet run -c Print</c>), and <c>epub</c> otherwise.
    /// </summary>
    public static string Target { get; } =
        string.Equals(BuildConfiguration.Of(typeof(Book).Assembly), "Print", StringComparison.OrdinalIgnoreCase) ? "print" : "epub";

    /// <summary>The notations the manuscript uses in addition to Markdown.</summary>
    public static MarkdownOptions Markdown { get; } = new() { Ruby = true, DoubleBracketEmphasis = true };
}
