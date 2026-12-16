using Microsoft.AspNetCore.Components;

namespace SwiboStyle.Ssg;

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

    /// <summary>The route templates that a component declares with <c>@page</c> directives, as they were written.</summary>
    /// <exception cref="ArgumentException">The component has no <c>@page</c> directive.</exception>
    internal static IReadOnlyList<string> DeclaredBy(Type component)
    {
        var templates = component
            .GetCustomAttributes(typeof(RouteAttribute), inherit: false)
            .Cast<RouteAttribute>()
            .Select(route => route.Template)
            .ToList();
        return templates.Count > 0
            ? templates
            : throw new ArgumentException($"{component} has no @page directive.", nameof(component));
    }

    /// <summary>The directory form of a route template: the template itself, with a trailing slash added when it has none.</summary>
    internal static string DirectoryForm(string template) => template.EndsWith('/') ? template : template + "/";

    /// <summary>Builds the path that the pattern answers for the given parameter values. Names are compared without regard to case.</summary>
    /// <exception cref="ArgumentException">
    /// A parameter has no value, or its value is not a string that the pattern would match as one segment.
    /// </exception>
    public string Format(IReadOnlyDictionary<string, object?> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var segments = _literals.Select((literal, index) => literal ?? ValueOf(_parameters[index]!));
        var path = "/" + string.Concat(segments.Select(segment => segment + "/"));
        return TryMatch(path, out _)
            ? path
            : throw new ArgumentException($"The values for the route '{Template}' do not make a path that it answers: '{path}'.", nameof(values));

        string ValueOf(string parameter)
            => values.FirstOrDefault(value => string.Equals(value.Key, parameter, StringComparison.OrdinalIgnoreCase)).Value is string { Length: > 0 } text
                ? text
                : throw new ArgumentException($"The route '{Template}' needs a non-empty string for '{parameter}'.", nameof(values));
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
