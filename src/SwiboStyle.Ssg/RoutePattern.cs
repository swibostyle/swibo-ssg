using Microsoft.AspNetCore.Components;

namespace SwiboStyle.Ssg;

/// <summary>
/// The shape of the paths that one route answers, such as <c>/news/{slug}/</c>.
/// </summary>
/// <remarks>
/// A pattern is a directory-style path. Each segment is either literal text or a parameter in braces,
/// and a parameter matches exactly one non-empty segment other than <c>.</c> and <c>..</c>.
/// The last segment may be a catch-all parameter, such as <c>{*path}</c>, which matches one or more such segments.
/// </remarks>
public sealed class RoutePattern
{
    private const string WildcardSegment = "*";
    private const string CatchAllPrefix = "{*";

    private readonly string?[] _literals;
    private readonly string?[] _parameters;

    private RoutePattern(string template, string?[] literals, string?[] parameters, bool hasCatchAll)
    {
        Template = template;
        _literals = literals;
        _parameters = parameters;
        HasCatchAll = hasCatchAll;
    }

    /// <summary>The pattern as it was written.</summary>
    public string Template { get; }

    /// <summary>Whether the last segment is a catch-all parameter, which matches one or more segments.</summary>
    public bool HasCatchAll { get; }

    /// <summary>The names of the parameters, in the order they appear.</summary>
    internal IReadOnlyList<string> ParameterNames => _parameters.OfType<string>().ToList();

    /// <summary>Parses a pattern.</summary>
    /// <exception cref="ArgumentException">
    /// The pattern is not a directory-style site path, a parameter is malformed, a parameter name is used twice,
    /// or a catch-all parameter is not the last segment.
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
        var hasCatchAll = false;
        for (var i = 0; i < segments.Length; i++)
        {
            var segment = segments[i];
            if (segment.StartsWith('{') && segment.EndsWith('}'))
            {
                var isCatchAll = segment.StartsWith(CatchAllPrefix, StringComparison.Ordinal);
                var name = segment[(isCatchAll ? CatchAllPrefix.Length : 1)..^1];
                if (isCatchAll && i != segments.Length - 1)
                {
                    throw new ArgumentException($"A catch-all route parameter must be the last segment: '{template}'.", nameof(template));
                }

                hasCatchAll = isCatchAll;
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
        return new RoutePattern(template, literals, parameters, hasCatchAll);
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
            : throw new ArgumentException($"{component} has no @page directive or [Route] attribute.", nameof(component));
    }

    /// <summary>The directory form of a route template: the template itself, with a trailing slash added when it has none.</summary>
    internal static string DirectoryForm(string template) => template.EndsWith('/') ? template : template + "/";

    /// <summary>Builds the path that the pattern answers for the given parameter values. Names are compared without regard to case.</summary>
    /// <remarks>The value of a catch-all parameter is one or more segments joined by <c>/</c>, such as <c>guide/start</c>.</remarks>
    /// <exception cref="ArgumentException">
    /// A parameter has no value, or its value is not a string that the pattern would match:
    /// one segment, or for a catch-all parameter, one or more segments joined by <c>/</c>.
    /// </exception>
    public string Format(IReadOnlyDictionary<string, object?> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var segments = _literals.Select((literal, index) => literal ?? ValueOf(_parameters[index]!));
        var path = "/" + string.Concat(segments.Select(segment => segment + "/"));
        return TryMatch(path, out var matched) && matched.All(value => value.Value == ValueOf(value.Key))
            ? path
            : throw new ArgumentException($"The values for the route '{Template}' do not make a path that it answers: '{path}'.", nameof(values));

        string ValueOf(string parameter)
            => values.FirstOrDefault(value => string.Equals(value.Key, parameter, StringComparison.OrdinalIgnoreCase)).Value is string { Length: > 0 } text
                ? text
                : throw new ArgumentException($"The route '{Template}' needs a non-empty string for '{parameter}'.", nameof(values));
    }

    /// <summary>
    /// Matches a path against the pattern and extracts the parameter values.
    /// The value of a catch-all parameter is the segments it matched, joined by <c>/</c>.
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
        if (HasCatchAll ? segments.Length < _literals.Length : segments.Length != _literals.Length)
        {
            return false;
        }

        if (segments.Any(segment => segment is "" or "." or ".."))
        {
            return false;
        }

        var matched = new Dictionary<string, string>();
        for (var i = 0; i < _literals.Length; i++)
        {
            if (_parameters[i] is { } name)
            {
                matched[name] = HasCatchAll && i == _literals.Length - 1 ? string.Join('/', segments[i..]) : segments[i];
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
    /// <exception cref="InvalidOperationException">The pattern has a catch-all parameter, which the wildcard form cannot express.</exception>
    public string ToWildcard()
        => HasCatchAll
            ? throw new InvalidOperationException($"The route '{Template}' has a catch-all parameter, which has no wildcard form.")
            : "/" + string.Concat(_literals.Select(literal => (literal ?? WildcardSegment) + "/"));

    /// <inheritdoc />
    public override string ToString() => Template;
}
