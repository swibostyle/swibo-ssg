using System.Globalization;
using System.Reflection;
using System.Runtime.ExceptionServices;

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

    public static EndpointDelegate Bind(RoutePattern pattern, Delegate handler)
    {
        var method = handler.Method;
        var returns = method.ReturnType;
        if (!typeof(IResult).IsAssignableFrom(returns) && returns != typeof(Task<IResult>) && returns != typeof(ValueTask<IResult>))
        {
            throw new ArgumentException(
                $"The handler of '{pattern}' returns {returns}. A handler returns IResult, Task<IResult> or ValueTask<IResult>; create the result with Results.",
                nameof(handler));
        }

        var sources = method.GetParameters().Select(parameter => SourceOf(pattern, parameter)).ToArray();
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

            return Invoke(pattern, handler, arguments);
        };
    }

    private static Source SourceOf(RoutePattern pattern, ParameterInfo parameter)
    {
        var type = parameter.ParameterType;
        if (type == typeof(EndpointContext))
        {
            return context => context;
        }

        if (type == typeof(FormFields))
        {
            return context => context.Form;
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
                $"and only {nameof(EndpointContext)}, {nameof(FormFields)} and {nameof(HostCalls)} are bound by type. " +
                "There is no query string, request body other than the form, or service container to take it from.",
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

    private static ValueTask<IResult> Invoke(RoutePattern pattern, Delegate handler, object?[] arguments)
    {
        object? returned;
        try
        {
            returned = handler.DynamicInvoke(arguments);
        }
        catch (TargetInvocationException exception) when (exception.InnerException is { } thrown)
        {
            ExceptionDispatchInfo.Capture(thrown).Throw();
            throw;
        }

        return returned switch
        {
            IResult result => new(result),
            Task<IResult> task => new(task),
            ValueTask<IResult> task => task,
            _ => throw new InvalidOperationException($"The handler of '{pattern}' returned no result."),
        };
    }
}
