using System.Globalization;
using System.Reflection;

namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// Turns a handler with parameters of its own into an <see cref="EndpointDelegate"/>, the way ASP.NET Core's minimal APIs
/// read a handler: route values by parameter name, everything else by parameter type.
/// </summary>
/// <remarks>
/// Only the handler's parameter list is read through reflection, once, when it is mapped. Whatever cannot be bound is
/// reported then, so a mistake stops the build of a site instead of a visitor's submission.
/// </remarks>
internal static class EndpointBinder
{
    private delegate object? Source(EndpointContext context);

    /// <summary>Binds a handler.</summary>
    /// <param name="pattern">The route the handler answers.</param>
    /// <param name="handler">The handler as it was written.</param>
    /// <param name="kind">What the handler answers, which decides what it may take and return.</param>
    /// <param name="takesJson">Whether the handler takes the body as JSON instead of a form.</param>
    public static EndpointDelegate Bind(RoutePattern pattern, Delegate handler, EndpointKind kind, out bool takesJson)
        => Bind(pattern, handler.Method, () => handler.Target, kind, out takesJson);

    /// <summary>Binds a method of a handler class.</summary>
    /// <param name="pattern">The route the method answers.</param>
    /// <param name="method">The method as it was written.</param>
    /// <param name="target">Gives the object the method is called on, for each request. It gives <see langword="null"/> for a static method.</param>
    /// <param name="kind">What the method answers, which decides what it may take and return.</param>
    /// <param name="takesJson">Whether the method takes the body as JSON instead of a form.</param>
    public static EndpointDelegate Bind(RoutePattern pattern, MethodInfo method, Func<object?> target, EndpointKind kind, out bool takesJson)
    {
        const string handler = "handler";
        var returns = method.ReturnType;
        if (kind == EndpointKind.Task)
        {
            if (returns != typeof(Task) && returns != typeof(ValueTask) && returns != typeof(void))
            {
                throw new ArgumentException(
                    $"The task at '{pattern}' returns {returns}. A task returns Task, ValueTask or nothing: no one is waiting for an answer.",
                    handler);
            }
        }
        else if (!typeof(IResult).IsAssignableFrom(returns) && returns != typeof(Task<IResult>) && returns != typeof(ValueTask<IResult>))
        {
            throw new ArgumentException(
                $"The handler of '{pattern}' returns {returns}. A handler returns IResult, Task<IResult> or ValueTask<IResult>; create the result with Results.",
                handler);
        }

        var parameters = method.GetParameters();
        takesJson = parameters.Any(parameter => parameter.ParameterType == typeof(JsonBody));
        if (takesJson && parameters.Any(parameter => parameter.ParameterType == typeof(FormFields)))
        {
            throw new ArgumentException(
                $"The handler of '{pattern}' takes both {nameof(FormFields)} and {nameof(JsonBody)}. A request has one body: a form or JSON.",
                handler);
        }

        var sources = parameters.Select(parameter => SourceOf(pattern, parameter, kind)).ToArray();
        return context =>
        {
            var arguments = new object?[sources.Length];
            for (var i = 0; i < sources.Length; i++)
            {
                // Only a route value that is not of the parameter's type has no value here.
                if ((arguments[i] = sources[i](context)) is null)
                {
                    return new(Results.StatusCode(400));
                }
            }

            return Invoke(pattern, method, target(), arguments);
        };
    }

    private static Source SourceOf(RoutePattern pattern, ParameterInfo parameter, EndpointKind kind)
    {
        var type = parameter.ParameterType;
        if (type == typeof(EndpointContext))
        {
            return context => context;
        }

        if (type == typeof(FormFields) || type == typeof(JsonBody))
        {
            if (kind != EndpointKind.Post)
            {
                throw new ArgumentException(
                    $"The parameter '{parameter.Name}' of the handler of '{pattern}' is a {type.Name}, but only a handler mapped with MapPost receives a body.",
                    nameof(pattern));
            }

            // The router answers a body of the other kind before the handler is called, so the JSON is there.
            return type == typeof(FormFields) ? context => context.Form : context => context.Json;
        }

        if (type == typeof(HostCalls))
        {
            return context => context.Host;
        }

        var name = pattern.ParameterNames.FirstOrDefault(name => string.Equals(name, parameter.Name, StringComparison.OrdinalIgnoreCase));
        if (name is null)
        {
            throw new ArgumentException(
                $"The parameter '{parameter.Name}' of the handler of '{pattern}' cannot be bound: the route has no parameter of that name, " +
                $"and only {nameof(EndpointContext)}, {nameof(FormFields)}, {nameof(JsonBody)} and {nameof(HostCalls)} are bound by type. " +
                "There is no query string or service container to take it from, and a body is not read into a type of your own.",
                nameof(pattern));
        }

        var parse = ParserOf(type) ?? throw new ArgumentException(
            $"The parameter '{parameter.Name}' of the handler of '{pattern}' is a {type}. A route value binds to string, int, long, bool or Guid.",
            nameof(pattern));
        return context => parse(context.RouteValues[name]);
    }

    private static Func<string, object?>? ParserOf(Type type)
    {
        if (type == typeof(string))
        {
            return text => text;
        }

        if (type == typeof(int))
        {
            return text => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;
        }

        if (type == typeof(long))
        {
            return text => long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;
        }

        if (type == typeof(bool))
        {
            return text => bool.TryParse(text, out var value) ? value : null;
        }

        if (type == typeof(Guid))
        {
            return text => Guid.TryParse(text, out var value) ? value : null;
        }

        return null;
    }

    private static ValueTask<IResult> Invoke(RoutePattern pattern, MethodInfo method, object? target, object?[] arguments)
    {
        var returned = method.Invoke(target, BindingFlags.DoNotWrapExceptions, binder: null, arguments, culture: null);

        return returned switch
        {
            IResult result => new(result),
            Task<IResult> task => new(task),
            ValueTask<IResult> task => task,
            Task task => new(Finish(task)),
            ValueTask task => new(Finish(task.AsTask())),
            null when method.ReturnType == typeof(void) => new(Finished),
            _ => throw new InvalidOperationException($"The handler of '{pattern}' returned no result."),
        };
    }

    private static IResult Finished => Results.StatusCode(204);

    private static async Task<IResult> Finish(Task task)
    {
        await task.ConfigureAwait(false);
        return Finished;
    }
}

/// <summary>What a handler answers.</summary>
internal enum EndpointKind
{
    /// <summary>A request for a page.</summary>
    Get,

    /// <summary>A submitted form or JSON.</summary>
    Post,

    /// <summary>A task the site started itself.</summary>
    Task,
}
