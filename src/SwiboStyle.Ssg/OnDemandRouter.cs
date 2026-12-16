using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using SwiboStyle.Ssg.Forms;

namespace SwiboStyle.Ssg;

/// <summary>
/// Declares the on-demand pages and the forms of a site as routes: a path pattern and the handler that answers it.
/// </summary>
/// <remarks>
/// Because routes are declared as data, the set of paths that can be rendered is known at build time
/// and can be handed to a host, which then rejects every other path without running the site's code.
/// </remarks>
public sealed class OnDemandRouter : IOnDemandSite, IFormSite
{
    private readonly List<(RoutePattern Pattern, Func<OnDemandContext, Page?> Handler)> _routes = [];

    private readonly List<(RoutePattern Pattern, Func<FormSubmission, FormResponse?> Handler)> _forms = [];

    /// <inheritdoc />
    public IReadOnlyList<RoutePattern> Routes => _routes.Select(route => route.Pattern).ToList();

    /// <inheritdoc />
    public IReadOnlyList<RoutePattern> FormRoutes => _forms.Select(form => form.Pattern).ToList();

    /// <summary>Adds a route.</summary>
    /// <param name="pattern">The path pattern, such as <c>/news/{slug}/</c>.</param>
    /// <param name="handler">Builds the page, or returns <see langword="null"/> when the matched path has no page after all.</param>
    /// <exception cref="ArgumentException">
    /// The pattern is invalid, has a catch-all parameter, or answers the same paths as a route added earlier.
    /// </exception>
    public OnDemandRouter Map(string pattern, Func<OnDemandContext, Page?> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _routes.Add((ParseNew(pattern, _routes.Select(route => route.Pattern)), handler));
        return this;
    }

    /// <summary>Adds a form: a path that accepts a submission.</summary>
    /// <param name="pattern">The path pattern, such as <c>/contact/</c>.</param>
    /// <param name="handler">
    /// Answers a submission, or returns <see langword="null"/> when the matched path has no form after all.
    /// It runs again from the start after each host call it asks for, so it must decide from its input alone; see <see cref="FormResponse"/>.
    /// </param>
    /// <exception cref="ArgumentException">
    /// The pattern is invalid, has a catch-all parameter, or answers the same paths as a form added earlier.
    /// </exception>
    /// <remarks>
    /// A form is separate from the page at the same path. That page can be mapped as an on-demand page or written at build time.
    /// </remarks>
    public OnDemandRouter MapForm(string pattern, Func<FormSubmission, FormResponse?> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _forms.Add((ParseNew(pattern, _forms.Select(form => form.Pattern)), handler));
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
        foreach (var template in RoutePattern.DeclaredBy(typeof(TComponent)))
        {
            Map(RoutePattern.DirectoryForm(template), context => PageFromRoute<TComponent>(context, parameters));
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

    /// <inheritdoc />
    public FormResponse? Submit(string path, DateTimeOffset now, FormFields fields)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(fields);
        foreach (var (pattern, handler) in _forms)
        {
            if (pattern.TryMatch(path, out var values))
            {
                return handler(new FormSubmission(path, now, fields, values));
            }
        }

        return null;
    }

    private static RoutePattern ParseNew(string pattern, IEnumerable<RoutePattern> mapped)
    {
        var parsed = RoutePattern.Parse(pattern);
        if (parsed.HasCatchAll)
        {
            throw new ArgumentException($"An on-demand route cannot have a catch-all parameter: '{pattern}'.", nameof(pattern));
        }

        if (mapped.Any(route => route.ToWildcard() == parsed.ToWildcard()))
        {
            throw new ArgumentException($"A route that answers the same paths as '{pattern}' is already mapped.", nameof(pattern));
        }

        return parsed;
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
