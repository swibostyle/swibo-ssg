namespace SwiboStyle.Ssg;

/// <summary>
/// What a route handler receives: the request, and the values of the parameters in the matched pattern.
/// </summary>
/// <param name="Request">The request being answered.</param>
/// <param name="RouteValues">The matched segment for each parameter name.</param>
public sealed record OnDemandContext(OnDemandRequest Request, IReadOnlyDictionary<string, string> RouteValues);
