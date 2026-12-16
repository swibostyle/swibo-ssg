namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// The forms and JSON endpoints of a site: the paths that accept a request sent with the <c>POST</c> method, and what answers one.
/// </summary>
public interface IFormSite
{
    /// <summary>The patterns of every path that <see cref="Submit"/> may answer. No other path accepts a submission.</summary>
    IReadOnlyList<RoutePattern> FormRoutes { get; }

    /// <summary>Starts answering a submission, or returns <see langword="null"/> when the site accepts none at its path.</summary>
    /// <param name="path">The site path the body was sent to.</param>
    /// <param name="now">The time of the submission.</param>
    /// <param name="body">The submitted form or JSON.</param>
    /// <param name="host">What the handler can ask the host to do, and wait for.</param>
    ValueTask<IResult>? Submit(string path, DateTimeOffset now, RequestBody body, HostCalls host);
}
