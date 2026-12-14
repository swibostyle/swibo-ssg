using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;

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

    /// <summary>
    /// Adds the routes that a component declares with <c>@page</c> directives.
    /// The values of route parameters are passed to the component as strings, under the names used in the directive.
    /// </summary>
    /// <param name="parameters">
    /// Supplies the component's other parameters, or returns <see langword="null"/> when the matched path has no page after all.
    /// </param>
    /// <exception cref="ArgumentException">
    /// The component has no <c>@page</c> directive, or one of its routes is invalid or already mapped.
    /// Route constraints, optional parameters and catch-all parameters are not supported.
    /// </exception>
    /// <remarks>A route written without a trailing slash is served in its directory form, like every on-demand page.</remarks>
    public OnDemandRouter MapPage<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TComponent>(
        Func<OnDemandContext, IReadOnlyDictionary<string, object?>?>? parameters = null)
        where TComponent : IComponent
    {
        var templates = typeof(TComponent)
            .GetCustomAttributes(typeof(RouteAttribute), inherit: false)
            .Cast<RouteAttribute>()
            .Select(route => route.Template)
            .ToList();
        if (templates.Count == 0)
        {
            throw new ArgumentException($"{typeof(TComponent)} has no @page directive.", nameof(TComponent));
        }

        foreach (var template in templates)
        {
            Map(template.EndsWith('/') ? template : template + "/", context => PageFromRoute<TComponent>(context, parameters));
        }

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

    private static Page? PageFromRoute<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TComponent>(
        OnDemandContext context,
        Func<OnDemandContext, IReadOnlyDictionary<string, object?>?>? parameters)
        where TComponent : IComponent
    {
        var merged = context.RouteValues.ToDictionary(value => value.Key, value => (object?)value.Value);
        if (parameters is not null)
        {
            if (parameters(context) is not { } supplied)
            {
                return null;
            }

            foreach (var (name, value) in supplied)
            {
                merged[name] = value;
            }
        }

        return Page.Create<TComponent>(context.Request.Path, merged);
    }
}
