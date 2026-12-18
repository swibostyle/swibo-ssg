namespace SwiboStyle.Ssg.Epub;

/// <summary>
/// Where the outputs of a site sit inside a book. A site serves a page at a directory (<c>/chapter/</c>, written as
/// <c>chapter/index.html</c>); a book has one file per page (<c>chapter.xhtml</c>), so links are rewritten to match.
/// </summary>
internal static class EpubPaths
{
    private const string IndexFile = "index.html";
    private static readonly string[] PageExtensions = [".html", ".htm", ".xhtml"];

    /// <summary>Whether a file written by the site is a page.</summary>
    public static bool IsPage(string relativeFile)
        => PageExtensions.Contains(Path.GetExtension(relativeFile), StringComparer.OrdinalIgnoreCase);

    /// <summary>The path inside the content directory of a file written by the site.</summary>
    public static string ForFile(string relativeFile)
    {
        if (!IsPage(relativeFile))
        {
            return relativeFile;
        }

        if (relativeFile == IndexFile)
        {
            return "index.xhtml";
        }

        var withoutIndex = relativeFile.EndsWith("/" + IndexFile, StringComparison.Ordinal)
            ? relativeFile[..^(IndexFile.Length + 1)]
            : relativeFile[..^Path.GetExtension(relativeFile).Length];
        return withoutIndex + ".xhtml";
    }

    /// <summary>The address a page is served at by the site, from the file the site wrote it to.</summary>
    public static string SiteAddress(string relativeFile)
        => relativeFile == IndexFile ? "/"
            : relativeFile.EndsWith("/" + IndexFile, StringComparison.Ordinal) ? "/" + relativeFile[..^IndexFile.Length]
            : "/" + relativeFile;

    /// <summary>The file the site writes for an absolute site address without query or fragment.</summary>
    public static string FileForAddress(string address)
        => (address.EndsWith('/') ? address + IndexFile : address).TrimStart('/');

    /// <summary>
    /// Resolves a reference written in a page against the address of that page, as a browser would.
    /// Returns <see langword="null"/> when the reference climbs out of the site.
    /// </summary>
    public static string? Resolve(string baseAddress, string reference)
    {
        var segments = reference.StartsWith('/')
            ? []
            : new List<string>(baseAddress.Split('/', StringSplitOptions.RemoveEmptyEntries));
        if (!reference.StartsWith('/') && !baseAddress.EndsWith('/') && segments.Count > 0)
        {
            segments.RemoveAt(segments.Count - 1);
        }

        foreach (var segment in reference.Split('/'))
        {
            switch (segment)
            {
                case "" or ".":
                    break;
                case "..":
                    if (segments.Count == 0)
                    {
                        return null;
                    }

                    segments.RemoveAt(segments.Count - 1);
                    break;
                default:
                    segments.Add(segment);
                    break;
            }
        }

        var resolved = "/" + string.Join('/', segments);
        var namesDirectory = reference.EndsWith('/') || reference is "." or ".."
            || reference.EndsWith("/.", StringComparison.Ordinal) || reference.EndsWith("/..", StringComparison.Ordinal);
        return namesDirectory && segments.Count > 0 ? resolved + "/" : resolved;
    }

    /// <summary>The reference that leads from one file of the book to another, with its segments percent-encoded.</summary>
    public static string Relative(string fromFile, string toFile)
    {
        var from = fromFile.Split('/')[..^1];
        var to = toFile.Split('/');
        var shared = 0;
        while (shared < from.Length && shared < to.Length - 1 && from[shared] == to[shared])
        {
            shared++;
        }

        return string.Concat(Enumerable.Repeat("../", from.Length - shared)) + string.Join('/', to[shared..].Select(Uri.EscapeDataString));
    }
}
