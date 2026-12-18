using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;

namespace SwiboStyle.Ssg.Markdown;

/// <summary>
/// Makes pages of the Markdown files in a directory, such as the <c>Pages</c> directory of a site's project,
/// where they sit next to the pages written as components.
/// </summary>
public static class MarkdownPages
{
    /// <summary>The name of the parameter through which the layout receives the <see cref="MarkdownDocument"/>.</summary>
    public const string DocumentParameter = "Document";

    /// <summary>
    /// Maps every Markdown file under <paramref name="directory"/> as a page, at the path its place in the directory gives it
    /// (see <see cref="MarkdownTree.SitePathFor"/>), rendered by <typeparamref name="TLayout"/>.
    /// </summary>
    /// <typeparam name="TLayout">
    /// The component that draws the page around the document. It declares a parameter named <c>Document</c>
    /// of type <see cref="MarkdownDocument"/>, and decides from the document's metadata what else to show.
    /// </typeparam>
    /// <param name="site">The site to add the pages to.</param>
    /// <param name="directory">The directory to read. Other files in it are left alone.</param>
    /// <returns>The documents that were mapped, in ordinal order of source path, for a table of contents or a list.</returns>
    public static IReadOnlyList<MarkdownDocument> MapMarkdownPages<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TLayout>(
        this StaticSite site,
        string directory)
        where TLayout : IComponent
        => site.MapMarkdownPages<TLayout>(directory, MarkdownOptions.Default);

    /// <summary>
    /// Maps every Markdown file under <paramref name="directory"/> as a page, as the overload without options does,
    /// reading the notations that <paramref name="options"/> turns on.
    /// </summary>
    /// <typeparam name="TLayout">The component that draws the page around the document.</typeparam>
    /// <param name="site">The site to add the pages to.</param>
    /// <param name="directory">The directory to read. Other files in it are left alone.</param>
    /// <param name="options">The notations to read in addition to Markdown, such as ruby.</param>
    /// <returns>The documents that were mapped, in ordinal order of source path.</returns>
    public static IReadOnlyList<MarkdownDocument> MapMarkdownPages<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TLayout>(
        this StaticSite site,
        string directory,
        MarkdownOptions options)
        where TLayout : IComponent
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentException.ThrowIfNullOrEmpty(directory);
        ArgumentNullException.ThrowIfNull(options);

        var documents = MarkdownTree.Load(directory, options);
        foreach (var document in documents)
        {
            site.MapPage(Page.Create<TLayout>(document.Path.Value, new Dictionary<string, object?> { [DocumentParameter] = document }));
        }

        return documents;
    }
}
