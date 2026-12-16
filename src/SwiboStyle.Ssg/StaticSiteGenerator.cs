namespace SwiboStyle.Ssg;

/// <summary>
/// Writes a site to a directory as static files.
/// </summary>
public static class StaticSiteGenerator
{
    /// <summary>Renders every page and writes each one to its file under <paramref name="outputDirectory"/>.</summary>
    /// <returns>The files written, relative to the output directory, in page order.</returns>
    /// <exception cref="InvalidOperationException">Two pages have the same path.</exception>
    public static async Task<IReadOnlyList<string>> WritePagesAsync(
        IEnumerable<Page> pages,
        PageRenderer renderer,
        string outputDirectory)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentException.ThrowIfNullOrEmpty(outputDirectory);

        var written = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var page in pages)
        {
            var relativeFile = page.Path.ToRelativeFile();
            if (!seen.Add(relativeFile))
            {
                throw new InvalidOperationException($"More than one page is written to '{relativeFile}'.");
            }

            var html = await renderer.RenderAsync(page);
            var file = Path.Combine(outputDirectory, relativeFile.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            await File.WriteAllTextAsync(file, html);
            written.Add(relativeFile);
        }

        return written;
    }

    /// <summary>Copies every file under <paramref name="sourceDirectory"/> that <paramref name="include"/> accepts, keeping its relative path.
    /// Files with a name that is never served (see <see cref="RefusedPaths"/>) are skipped.</summary>
    /// <param name="sourceDirectory">The directory to copy from.</param>
    /// <param name="outputDirectory">The directory to copy into.</param>
    /// <param name="include">Decides, from the relative path with <c>/</c> separators, whether a file is copied. Every file is copied when omitted.</param>
    /// <returns>The files copied, relative to the output directory, in ordinal order.</returns>
    public static IReadOnlyList<string> CopyFiles(
        string sourceDirectory,
        string outputDirectory,
        Func<string, bool>? include = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(sourceDirectory);
        ArgumentException.ThrowIfNullOrEmpty(outputDirectory);

        var copied = new List<string>();
        foreach (var source in Directory.EnumerateFiles(sourceDirectory, "*", SearchOption.AllDirectories))
        {
            var relativeFile = Path.GetRelativePath(sourceDirectory, source).Replace(Path.DirectorySeparatorChar, '/');
            if (RefusedPaths.IsRefused(relativeFile) || (include is not null && !include(relativeFile)))
            {
                continue;
            }

            var target = Path.Combine(outputDirectory, relativeFile.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target, overwrite: true);
            copied.Add(relativeFile);
        }

        copied.Sort(StringComparer.Ordinal);
        return copied;
    }
}
