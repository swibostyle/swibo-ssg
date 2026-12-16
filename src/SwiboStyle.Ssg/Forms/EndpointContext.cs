namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// Everything an endpoint may depend on while it answers one request.
/// </summary>
/// <param name="Path">The site path of the request.</param>
/// <param name="Now">The time of the request. It stays the same while the handler's host calls are performed.</param>
/// <param name="Form">The submitted text fields. Empty when the request is not a form submission.</param>
/// <param name="RouteValues">The matched segment for each parameter name in the route.</param>
/// <param name="Host">What the handler can ask the host to do.</param>
public sealed record EndpointContext(
    string Path,
    DateTimeOffset Now,
    FormFields Form,
    IReadOnlyDictionary<string, string> RouteValues,
    HostCalls Host)
{
    /// <summary>The submitted JSON, or <see langword="null"/> when the request has none.</summary>
    public JsonBody? Json { get; init; }
}

/// <summary>
/// An endpoint in its plain form: it takes everything from the context, and nothing is looked up from its parameters.
/// </summary>
/// <remarks>
/// A handler with any other parameters is turned into this form when it is mapped.
/// Code generated at build time can map this form directly and skip that step.
/// </remarks>
public delegate ValueTask<IResult> EndpointDelegate(EndpointContext context);
