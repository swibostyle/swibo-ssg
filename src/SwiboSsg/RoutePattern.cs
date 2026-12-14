namespace SwiboSsg;

/// <summary>
/// The shape of the paths that one on-demand route answers, such as <c>/news/{slug}/</c>.
/// </summary>
/// <remarks>
/// A pattern is a directory-style path. Each segment is either literal text or a parameter in braces,
/// and a parameter matches exactly one non-empty segment other than <c>.</c> and <c>..</c>.
/// </remarks>
public sealed class RoutePattern
{
    private const string WildcardSegment = "*";

    private readonly string?[] _literals;
    private readonly string?[] _parameters;

    private RoutePattern(string template, string?[] literals, string?[] parameters)
    {
        Template = template;
        _literals = literals;
        _parameters = parameters;
    }

    /// <summary>The pattern as it was written.</summary>
    public string Template { get; }

    /// <summary>Parses a pattern.</summary>
    /// <exception cref="ArgumentException">
    /// The pattern is not a directory-style site path, a parameter is malformed, or a parameter name is used twice.
    /// </exception>
    public static RoutePattern Parse(string template)
    {
        ArgumentNullException.ThrowIfNull(template);
        if (!template.StartsWith('/') || !template.EndsWith('/'))
        {
            throw new ArgumentException($"A route pattern must start and end with '/': '{template}'.", nameof(template));
        }

        var segments = template.Split('/')[1..^1];
        var literals = new string?[segments.Length];
        var parameters = new string?[segments.Length];
        for (var i = 0; i < segments.Length; i++)
        {
            var segment = segments[i];
            if (segment.StartsWith('{') && segment.EndsWith('}'))
            {
                var name = segment[1..^1];
                if (name.Length == 0 || !name.All(char.IsAsciiLetterOrDigit) || parameters.Contains(name))
                {
                    throw new ArgumentException($"A route parameter needs a unique name of ASCII letters and digits: '{template}'.", nameof(template));
                }

                parameters[i] = name;
            }
            else if (segment.AsSpan().IndexOfAny('{', '}', '*') >= 0)
            {
                throw new ArgumentException($"A route segment is either literal text or one parameter in braces: '{template}'.", nameof(template));
            }
            else
            {
                literals[i] = segment;
            }
        }

        if (literals.Any(literal => literal is not null && RefusedPaths.IsRefusedName(literal)))
        {
            throw new ArgumentException($"A route pattern must not contain a name that is never served: '{template}'.", nameof(template));
        }

        // Checks the literal parts with the same rules as any other site path.
        SitePath.Parse("/" + string.Concat(literals.Select(literal => (literal ?? "parameter") + "/")));
        return new RoutePattern(template, literals, parameters);
    }

    /// <summary>
    /// Matches a path against the pattern and extracts the parameter values.
    /// A path with a name that is never served (see <see cref="RefusedPaths"/>) matches no pattern.
    /// </summary>
    public bool TryMatch(string path, out IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(path);
        values = new Dictionary<string, string>();
        if (!path.StartsWith('/') || !path.EndsWith('/') || RefusedPaths.IsRefused(path))
        {
            return false;
        }

        var segments = path.Split('/')[1..^1];
        if (segments.Length != _literals.Length)
        {
            return false;
        }

        var matched = new Dictionary<string, string>();
        for (var i = 0; i < segments.Length; i++)
        {
            if (_parameters[i] is { } name)
            {
                if (segments[i] is "" or "." or "..")
                {
                    return false;
                }

                matched[name] = segments[i];
            }
            else if (!string.Equals(segments[i], _literals[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        values = matched;
        return true;
    }

    /// <summary>
    /// The pattern with every parameter replaced by <c>*</c>, such as <c>/news/*/</c>.
    /// Two patterns with the same wildcard form answer the same paths. Hosts use this form to match paths without the site's code.
    /// </summary>
    public string ToWildcard()
        => "/" + string.Concat(_literals.Select(literal => (literal ?? WildcardSegment) + "/"));

    /// <inheritdoc />
    public override string ToString() => Template;
}
