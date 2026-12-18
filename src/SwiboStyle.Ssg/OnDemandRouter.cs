using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using SwiboStyle.Ssg.Forms;

namespace SwiboStyle.Ssg;

/// <summary>
/// Declares the on-demand pages, the forms and JSON endpoints, and the tasks of a site as routes: a path pattern and the handler that answers it.
/// </summary>
/// <remarks>
/// Because routes are declared as data, the set of paths that can be rendered is known at build time
/// and can be handed to a host, which then rejects every other path without running the site's code.
/// </remarks>
public sealed class OnDemandRouter : IOnDemandSite, IFormSite, IEndpointSite
{
    private readonly List<(RoutePattern Pattern, EndpointDelegate Handler)> _routes = [];

    private readonly List<(RoutePattern Pattern, EndpointDelegate Handler, bool TakesJson)> _forms = [];

    private readonly List<(RoutePattern Pattern, EndpointDelegate Handler)> _tasks = [];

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
        EndpointDelegate bound = context =>
        {
            var page = handler(new OnDemandContext(new OnDemandRequest(context.Path, context.Now), context.RouteValues));
            return new(page is null ? Results.NotFound() : Results.Page(page));
        };
        _routes.Add((ParseNew(pattern, _routes.Select(route => route.Pattern)), bound));
        return this;
    }

    /// <summary>Adds an on-demand page whose handler can wait for its host, for example to look up what the page shows in a database.</summary>
    /// <param name="pattern">The path pattern, such as <c>/books/{isbn}/</c>.</param>
    /// <param name="handler">
    /// Answers a request, like a handler of ASP.NET Core's minimal APIs. It returns an <see cref="IResult"/> made with <see cref="Results"/>,
    /// directly or as a <see cref="Task{TResult}"/> or <see cref="ValueTask{TResult}"/>, and can <see langword="await"/> the calls of <see cref="HostCalls"/>.
    /// A parameter named like a route parameter receives its value as a <see cref="string"/>, <see cref="int"/>, <see cref="long"/>,
    /// <see cref="bool"/> or <see cref="Guid"/>; a value that is not of that type is answered with status 400 without calling the handler.
    /// A parameter of the type <see cref="HostCalls"/> or <see cref="EndpointContext"/> receives that part of the request.
    /// </param>
    /// <exception cref="ArgumentException">
    /// The pattern is invalid, has a catch-all parameter, or answers the same paths as a route added earlier;
    /// or the handler has a parameter that cannot be bound, or returns something else than a result.
    /// </exception>
    /// <remarks>
    /// A page answered with <see cref="Results.Page"/> is stored by the host like every on-demand page, and served to everyone who asks for the path.
    /// It must not depend on who asks. Any other answer is not stored. There is no query string to bind parameters from.
    /// </remarks>
    public OnDemandRouter MapGet(string pattern, Delegate handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var parsed = ParseNew(pattern, _routes.Select(route => route.Pattern));
        _routes.Add((parsed, EndpointBinder.Bind(parsed, handler, EndpointKind.Get, out _)));
        return this;
    }

    /// <summary>Adds an on-demand page whose handler takes everything from the <see cref="EndpointContext"/>. Nothing is read from its parameter list.</summary>
    /// <param name="pattern">The path pattern, such as <c>/books/{isbn}/</c>.</param>
    /// <param name="handler">Answers a request.</param>
    /// <exception cref="ArgumentException">
    /// The pattern is invalid, has a catch-all parameter, or answers the same paths as a route added earlier.
    /// </exception>
    public OnDemandRouter MapGet(string pattern, EndpointDelegate handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _routes.Add((ParseNew(pattern, _routes.Select(route => route.Pattern)), handler));
        return this;
    }

    /// <summary>Adds a form or a JSON endpoint: a path that accepts a request sent with the <c>POST</c> method.</summary>
    /// <param name="pattern">The path pattern, such as <c>/contact/</c> or <c>/rooms/{id}/</c>.</param>
    /// <param name="handler">
    /// Answers a submission, like a handler of ASP.NET Core's minimal APIs. It returns an <see cref="IResult"/> made with <see cref="Results"/>,
    /// directly or as a <see cref="Task{TResult}"/> or <see cref="ValueTask{TResult}"/>, and can <see langword="await"/> the calls of <see cref="HostCalls"/>.
    /// A parameter named like a route parameter receives its value as a <see cref="string"/>, <see cref="int"/>, <see cref="long"/>,
    /// <see cref="bool"/> or <see cref="Guid"/>; a value that is not of that type is answered with status 400 without calling the handler.
    /// A parameter of the type <see cref="FormFields"/>, <see cref="HostCalls"/> or <see cref="EndpointContext"/> receives that part of the submission.
    /// A handler with a parameter of the type <see cref="JsonBody"/> accepts JSON instead of a form.
    /// </param>
    /// <exception cref="ArgumentException">
    /// The pattern is invalid, has a catch-all parameter, or answers the same paths as a form added earlier;
    /// or the handler has a parameter that cannot be bound, or returns something else than a result.
    /// </exception>
    /// <remarks>
    /// A form is separate from the page at the same path. That page can be mapped as an on-demand page or written at build time.
    /// A body of the other kind is answered with status 415 without calling the handler.
    /// There is no query string or service container to bind parameters from, and JSON is not read into a type through reflection.
    /// </remarks>
    public OnDemandRouter MapPost(string pattern, Delegate handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var parsed = ParseNew(pattern, _forms.Select(form => form.Pattern));
        var bound = EndpointBinder.Bind(parsed, handler, EndpointKind.Post, out var takesJson);
        _forms.Add((parsed, bound, takesJson));
        return this;
    }

    /// <summary>Adds a form whose handler takes everything from the <see cref="EndpointContext"/>. Nothing is read from its parameter list.</summary>
    /// <param name="pattern">The path pattern, such as <c>/contact/</c>.</param>
    /// <param name="handler">Answers a submission.</param>
    /// <param name="takesJson">Whether the path accepts JSON instead of a form.</param>
    /// <exception cref="ArgumentException">
    /// The pattern is invalid, has a catch-all parameter, or answers the same paths as a form added earlier.
    /// </exception>
    public OnDemandRouter MapPost(string pattern, EndpointDelegate handler, bool takesJson = false)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _forms.Add((ParseNew(pattern, _forms.Select(form => form.Pattern)), handler, takesJson));
        return this;
    }

    /// <summary>
    /// Adds what a handler class answers, at the routes its <c>[Route]</c> attributes declare, like a page model of Razor Pages:
    /// its method <c>OnGet</c> or <c>OnGetAsync</c> answers a request for a page, and <c>OnPost</c> or <c>OnPostAsync</c> a submission.
    /// </summary>
    /// <typeparam name="THandler">
    /// A class with a public constructor without parameters. An object of it is created for each request.
    /// The methods are bound like the handlers of <see cref="MapGet(string, Delegate)"/> and <see cref="MapPost(string, Delegate)"/>, and may be static.
    /// </typeparam>
    /// <exception cref="ArgumentException">
    /// The class has no <c>[Route]</c> attribute or none of those methods, a route is invalid or already mapped, or a method cannot be bound.
    /// </exception>
    /// <remarks>
    /// The attribute is the one a <c>@page</c> directive produces. A class without <c>OnGet</c> leaves the page at its route to a component,
    /// mapped on demand or written at build time.
    /// </remarks>
    public OnDemandRouter MapHandler<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] THandler>()
        where THandler : class, new()
    {
        var get = HandlerMethod(typeof(THandler), "OnGet");
        var post = HandlerMethod(typeof(THandler), "OnPost");
        if (get is null && post is null)
        {
            throw new ArgumentException($"{typeof(THandler)} has no public method named OnGet, OnGetAsync, OnPost or OnPostAsync.", nameof(THandler));
        }

        foreach (var template in RoutePattern.DeclaredBy(typeof(THandler)))
        {
            if (get is not null)
            {
                var parsed = ParseNew(RoutePattern.DirectoryForm(template), _routes.Select(route => route.Pattern));
                _routes.Add((parsed, EndpointBinder.Bind(parsed, get, TargetOf<THandler>(get), EndpointKind.Get, out _)));
            }

            if (post is not null)
            {
                var parsed = ParseNew(RoutePattern.DirectoryForm(template), _forms.Select(form => form.Pattern));
                _forms.Add((parsed, EndpointBinder.Bind(parsed, post, TargetOf<THandler>(post), EndpointKind.Post, out var takesJson), takesJson));
            }
        }

        return this;
    }

    private static MethodInfo? HandlerMethod(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] Type handler, string name)
    {
        var found = handler.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
            .Where(method => method.Name == name || method.Name == name + "Async")
            .ToList();
        return found.Count <= 1
            ? found.SingleOrDefault()
            : throw new ArgumentException($"{handler} has more than one method named {name} or {name}Async.", nameof(handler));
    }

    private static Func<object?> TargetOf<THandler>(MethodInfo method)
        where THandler : class, new()
        => method.IsStatic ? () => null : () => new THandler();

    /// <summary>
    /// Adds a task: work that a handler starts with <see cref="HostCalls.StartTaskAsync"/>, and that the host runs after the answer has been sent.
    /// </summary>
    /// <param name="pattern">The path pattern that names the task, such as <c>/refresh/{isbn}/</c>.</param>
    /// <param name="handler">
    /// Does the work. It returns nothing, a <see cref="Task"/> or a <see cref="ValueTask"/>, and can <see langword="await"/> the calls of <see cref="HostCalls"/>.
    /// Its parameters are bound like those of <see cref="MapGet(string, Delegate)"/>.
    /// </param>
    /// <exception cref="ArgumentException">
    /// The pattern is invalid, has a catch-all parameter, or names the same paths as a task added earlier;
    /// or the handler has a parameter that cannot be bound, or returns a value.
    /// </exception>
    /// <remarks>
    /// A task has no address: no request from outside reaches it, and its path is not written to the list of routes.
    /// Only the site's own handlers start it, so whatever is in its path was put there by the site.
    /// </remarks>
    public OnDemandRouter MapTask(string pattern, Delegate handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var parsed = ParseNew(pattern, _tasks.Select(task => task.Pattern));
        _tasks.Add((parsed, EndpointBinder.Bind(parsed, handler, EndpointKind.Task, out _)));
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
    /// <exception cref="InvalidOperationException">The page at the path waits for its host. Ask for it with <see cref="Get"/>.</exception>
    public Page? Resolve(OnDemandRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (Get(request.Path, request.Now, NoHost.Instance) is not { } answer)
        {
            return null;
        }

        if (!answer.IsCompleted)
        {
            throw new InvalidOperationException(
                $"The page at '{request.Path}' waits for its host, so it cannot be resolved without one. Use {nameof(Get)} and perform the host calls.");
        }

        return answer.GetAwaiter().GetResult() switch
        {
            PageResult shown => shown.Page,
            NotFoundResult => null,
            _ => throw new InvalidOperationException($"The handler of '{request.Path}' answered with something that is not a page."),
        };
    }

    /// <inheritdoc />
    public ValueTask<IResult>? Get(string path, DateTimeOffset now, HostCalls host)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(host);
        foreach (var (pattern, handler) in _routes)
        {
            if (pattern.TryMatch(path, out var values))
            {
                return handler(new EndpointContext(path, now, FormFields.Empty, values, host));
            }
        }

        return null;
    }

    /// <inheritdoc />
    public ValueTask<IResult>? Submit(string path, DateTimeOffset now, RequestBody body, HostCalls host)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(host);
        foreach (var (pattern, handler, takesJson) in _forms)
        {
            if (pattern.TryMatch(path, out var values))
            {
                return takesJson == body.Json is not null
                    ? handler(new EndpointContext(path, now, body.Form, values, host) { Json = body.Json })
                    : new(Results.StatusCode(415));
            }
        }

        return null;
    }

    /// <inheritdoc />
    public ValueTask<IResult>? RunTask(string path, DateTimeOffset now, HostCalls host)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(host);
        foreach (var (pattern, handler) in _tasks)
        {
            if (pattern.TryMatch(path, out var values))
            {
                return handler(new EndpointContext(path, now, FormFields.Empty, values, host));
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

    /// <summary>Stands in for the host where there is none. A handler that asks it for anything never continues.</summary>
    private sealed class NoHost : HostCalls
    {
        public static NoHost Instance { get; } = new();

        public override Task<HostCallResult> CallAsync(HostCall call) => new TaskCompletionSource<HostCallResult>().Task;
    }
}
