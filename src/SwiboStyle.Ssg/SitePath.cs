namespace SwiboStyle.Ssg;

/// <summary>
/// An absolute path within a site, validated so that it can never point outside the output directory.
/// </summary>
public readonly record struct SitePath
{
    private const string DirectoryIndexFile = "index.html";

    // ':' is excluded because a segment such as "C:" becomes a drive-qualified file path on Windows,
    // which would replace the output directory instead of being placed under it.
    private static readonly System.Buffers.SearchValues<char> ForbiddenCharacters = System.Buffers.SearchValues.Create(
        "\\:?#" + string.Concat(Enumerable.Range(0, 32).Select(code => (char)code)));

    private SitePath(string value) => Value = value;

    /// <summary>The path, always starting with <c>/</c>.</summary>
    public string Value { get; }

    /// <summary>Whether the path names a directory-style page, served from its <c>index.html</c>.</summary>
    public bool IsDirectory => Value.EndsWith('/');

    /// <summary>Parses and validates a site path.</summary>
    /// <exception cref="ArgumentException">The path is not absolute, has an empty, <c>.</c> or <c>..</c> segment, contains a character that is unsafe in a file path, or contains a name that is never served (see <see cref="RefusedPaths"/>).</exception>
    public static SitePath Parse(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!value.StartsWith('/'))
        {
            throw new ArgumentException($"A site path must start with '/': '{value}'.", nameof(value));
        }

        if (value.AsSpan().IndexOfAny(ForbiddenCharacters) >= 0)
        {
            throw new ArgumentException($"A site path must not contain '\\', ':', '?', '#' or control characters: '{value}'.", nameof(value));
        }

        var segments = value.Split('/');
        for (var i = 1; i < segments.Length; i++)
        {
            var isTrailingSlash = i == segments.Length - 1 && segments[i].Length == 0;
            if (!isTrailingSlash && segments[i] is "" or "." or "..")
            {
                throw new ArgumentException($"A site path must not have an empty, '.' or '..' segment: '{value}'.", nameof(value));
            }
        }

        if (RefusedPaths.IsRefused(value))
        {
            throw new ArgumentException($"A site path must not contain a name that is never served: '{value}'.", nameof(value));
        }

        return new SitePath(value);
    }

    /// <summary>The file this path is written to, relative to the output directory, using <c>/</c> separators.</summary>
    public string ToRelativeFile()
        => IsDirectory ? Value[1..] + DirectoryIndexFile : Value[1..];

    /// <inheritdoc />
    public override string ToString() => Value;
}
