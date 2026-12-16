namespace SwiboStyle.Ssg;

/// <summary>
/// Everything a page rendered on request may depend on.
/// </summary>
/// <remarks>
/// The current time is part of the request, not read from a clock while rendering,
/// so that the same request always produces the same output on every host.
/// </remarks>
/// <param name="Path">The requested site path.</param>
/// <param name="Now">The time of the request.</param>
public sealed record OnDemandRequest(string Path, DateTimeOffset Now);
