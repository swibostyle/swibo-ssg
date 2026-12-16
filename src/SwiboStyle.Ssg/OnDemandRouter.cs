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

    private readonly List<(RoutePattern Pattern, EndpointDelegate Handler)> _forms = [];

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

    /// <summary>Adds a form: a path that accepts a submission, sent with the <c>POST</c> method.</summary>
    /// <param name="pattern">The path pattern, such as <c>/contact/</c> or <c>/rooms/{id}/</c>.</param>
    /// <param name="handler">
    /// Answers a submission, like a handler of ASP.NET Core's minimal APIs. It returns an <see cref="IResult"/> made with <see cref="Results"/>,
    /// directly or as a <see cref="Task{TResult}"/> or <see cref="ValueTask{TResult}"/>, and can <see langword="await"/> the calls of <see cref="HostCalls"/>.
    /// A parameter named like a route parameter receives its value as a <see cref="string"/>, <see cref="int"/>, <see cref="long"/>,
    /// <see cref="bool"/> or <see cref="Guid"/>; a value that is not of that type is answered with status 400 without calling the handler.
    /// A parameter of the type <see cref="FormFields"/>, <see cref="HostCalls"/> or <see cref="EndpointContext"/> receives that part of the submission.
    /// </param>
    /// <exception cref="ArgumentException">
    /// The pattern is invalid, has a catch-all parameter, or answers the same paths as a form added earlier;
    /// or the handler has a parameter that cannot be bound, or returns something else than a result.
    /// </exception>
    /// <remarks>
    /// A form is separate from the page at the same path. That page can be mapped as an on-demand page or written at build time.
    /// The body of a submission is always a form: there is no query string, JSON body or service container to bind parameters from.
    /// </remarks>
    public OnDemandRouter MapPost(string pattern, Delegate handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var parsed = ParseNew(pattern, _forms.Select(form => form.Pattern));
        _forms.Add((parsed, EndpointBinder.Bind(parsed, handler)));
        return this;
    }

    /// <summary>Adds a form whose handler takes everything from the <see cref="EndpointContext"/>. Nothing is read from its parameter list.</summary>
    /// <param name="pattern">The path pattern, such as <c>/contact/</c>.</param>
    /// <param name="handler">Answers a submission.</param>
    /// <exception cref="ArgumentException">
    /// The pattern is invalid, has a catch-all parameter, or answers the same paths as a form added earlier.
    /// </exception>
    public OnDemandRouter MapPost(string pattern, EndpointDelegate handler)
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
    public ValueTask<IResult>? Submit(string path, DateTimeOffset now, FormFields form, HostCalls host)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(host);
        foreach (var (pattern, handler) in _forms)
        {
            if (pattern.TryMatch(path, out var values))
            {
                return handler(new EndpointContext(path, now, form, values, host));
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
