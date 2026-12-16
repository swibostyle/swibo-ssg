namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// The forms of a site: the paths that accept a submission, and what answers one.
/// </summary>
public interface IFormSite
{
    /// <summary>The patterns of every path that <see cref="Submit"/> may answer. No other path accepts a submission.</summary>
    IReadOnlyList<RoutePattern> FormRoutes { get; }

    /// <summary>Starts answering a submission, or returns <see langword="null"/> when the site has no form at its path.</summary>
    /// <param name="path">The site path the form was submitted to.</param>
    /// <param name="now">The time of the submission.</param>
    /// <param name="form">The submitted text fields.</param>
    /// <param name="host">What the handler can ask the host to do, and wait for.</param>
    ValueTask<IResult>? Submit(string path, DateTimeOffset now, FormFields form, HostCalls host);
}
