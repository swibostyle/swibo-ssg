namespace SwiboStyle.Ssg.Markdown;

/// <summary>
/// The notations that are read in addition to Markdown. All of them are off unless a site turns them on,
/// so that text which happens to contain the same characters is left as it is.
/// </summary>
public sealed record MarkdownOptions
{
    /// <summary>Markdown alone, with no additional notation.</summary>
    public static MarkdownOptions Default { get; } = new();

    /// <summary>
    /// Whether ruby is read in the notation used by Japanese novel sites: <c>｜base《reading》</c>,
    /// or <c>漢字《reading》</c> where the base is the run of kanji just before the brackets.
    /// A bar directly before <c>《</c> shows the bracket as it is.
    /// </summary>
    public bool Ruby { get; init; }

    /// <summary>Whether <c>《《text》》</c> is read as strong emphasis.</summary>
    public bool DoubleBracketEmphasis { get; init; }

    /// <summary>
    /// Whether a line break inside a paragraph is kept as a line break (<c>&lt;br&gt;</c>), as a manuscript of a novel
    /// expects where each line of dialogue is a line of its own. Without it, a line break is a space, or nothing
    /// between two characters of a script written without spaces.
    /// </summary>
    public bool HardLineBreaks { get; init; }
}
