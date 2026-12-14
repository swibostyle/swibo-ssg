namespace SwiboSsg;

/// <summary>
/// Declares the on-demand pages of a site as routes: a path pattern and the handler that builds the page.
/// </summary>
/// <remarks>
/// Because routes are declared as data, the set of paths that can be rendered is known at build time
/// and can be handed to a host, which then rejects every other path without running the site's code.
/// </remarks>
public sealed class OnDemandRouter : IOnDemandSite
{
    private readonly List<(RoutePattern Pattern, Func<OnDemandContext, Page?> Handler)> _routes = [];

    /// <inheritdoc />
    public IReadOnlyList<RoutePattern> Routes => _routes.Select(route => route.Pattern).ToList();

    /// <summary>Adds a route.</summary>
    /// <param name="pattern">The path pattern, such as <c>/news/{slug}/</c>.</param>
    /// <param name="handler">Builds the page, or returns <see langword="null"/> when the matched path has no page after all.</param>
    /// <exception cref="ArgumentException">The pattern is invalid, or answers the same paths as a route added earlier.</exception>
    public OnDemandRouter Map(string pattern, Func<OnDemandContext, Page?> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var parsed = RoutePattern.Parse(pattern);
        if (_routes.Any(route => route.Pattern.ToWildcard() == parsed.ToWildcard()))
        {
            throw new ArgumentException($"A route that answers the same paths as '{pattern}' is already mapped.", nameof(pattern));
        }

        _routes.Add((parsed, handler));
        return this;
    }

    /// <inheritdoc />
    public Page? Resolve(OnDemandRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        foreach (var (pattern, handler) in _routes)
        {
            if (pattern.TryMatch(request.Path, out var values))
            {
                return handler(new OnDemandContext(request, values));
            }
        }

        return null;
    }
}
