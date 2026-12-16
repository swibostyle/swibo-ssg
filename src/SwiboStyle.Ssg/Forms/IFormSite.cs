namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// The forms of a site: the paths that accept a submission, and what answers one.
/// </summary>
public interface IFormSite
{
    /// <summary>The patterns of every path that <see cref="Submit"/> may answer. No other path accepts a submission.</summary>
    IReadOnlyList<RoutePattern> FormRoutes { get; }

    /// <summary>Answers a submission, or returns <see langword="null"/> when the site has no form at its path.</summary>
    FormResponse? Submit(string path, DateTimeOffset now, FormFields fields);
}
