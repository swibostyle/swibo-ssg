namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// Everything an endpoint may depend on while it answers one submission.
/// </summary>
/// <param name="Path">The site path the form was submitted to.</param>
/// <param name="Now">The time of the submission. It stays the same while the handler's host calls are performed.</param>
/// <param name="Form">The submitted text fields.</param>
/// <param name="RouteValues">The matched segment for each parameter name in the route.</param>
/// <param name="Host">What the handler can ask the host to do.</param>
public sealed record EndpointContext(
    string Path,
    DateTimeOffset Now,
    FormFields Form,
    IReadOnlyDictionary<string, string> RouteValues,
    HostCalls Host);

/// <summary>
/// An endpoint in its plain form: it takes everything from the context, and nothing is looked up from its parameters.
/// </summary>
/// <remarks>
/// A handler with any other parameters is turned into this form when it is mapped.
/// Code generated at build time can map this form directly and skip that step.
/// </remarks>
public delegate ValueTask<IResult> EndpointDelegate(EndpointContext context);
