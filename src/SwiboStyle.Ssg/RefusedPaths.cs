namespace SwiboStyle.Ssg;

/// <summary>
/// Names that a site never serves, whatever its routes and content say: hidden files and directories,
/// configuration and secrets files, and instructions written for coding agents.
/// </summary>
/// <remarks>
/// Such files end up next to content by accident, and public sites are probed for them constantly.
/// Refusing them here, by default, means that a broad route or a careless copy cannot publish one.
/// </remarks>
public static class RefusedPaths
{
    private const string WellKnownDirectory = ".well-known";
    private static readonly string[] RefusedNames = ["AGENTS.md", "CLAUDE.md"];

    /// <summary>Whether any segment of a path, with <c>/</c> separators, is a refused name.</summary>
    public static bool IsRefused(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        foreach (var segment in path.Split('/'))
        {
            if (IsRefusedName(segment))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether one file or directory name is refused. Names are compared without regard to case.</summary>
    public static bool IsRefusedName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return (name.StartsWith('.') && name is not ("." or "..") && !Is(name, WellKnownDirectory))
            || name.EndsWith(".env", StringComparison.OrdinalIgnoreCase)
            || RefusedNames.Any(refused => Is(name, refused))
            || (name.StartsWith("appsettings.", StringComparison.OrdinalIgnoreCase)
                && name.EndsWith(".json", StringComparison.OrdinalIgnoreCase));
    }

    private static bool Is(string name, string other) => string.Equals(name, other, StringComparison.OrdinalIgnoreCase);
}
