namespace SwiboStyle.Ssg.Markdown;

/// <summary>
/// Marks a component as written in a <c>.md.razor</c> file: Markdown with components in it.
/// The build writes it for each such file; it is not written by hand.
/// </summary>
/// <param name="sourceFile">The file's path relative to the project, using <c>/</c> separators.</param>
/// <param name="frontMatter">The front matter the file starts with, including its <c>---</c> lines, or an empty string.</param>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class MarkdownSourceAttribute(string sourceFile, string frontMatter) : Attribute
{
    /// <summary>The file's path relative to the project, using <c>/</c> separators.</summary>
    public string SourceFile { get; } = sourceFile;

    /// <summary>The front matter the file starts with, including its <c>---</c> lines, or an empty string.</summary>
    public string FrontMatter { get; } = frontMatter;
}
