namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// Everything a form handler may depend on, besides the results of the host calls it asks for.
/// </summary>
/// <param name="Path">The site path the form was submitted to.</param>
/// <param name="Now">The time of the submission. It stays the same while the handler's host calls are performed.</param>
/// <param name="Fields">The submitted text fields.</param>
/// <param name="RouteValues">The matched segment for each parameter name in the route.</param>
public sealed record FormSubmission(
    string Path,
    DateTimeOffset Now,
    FormFields Fields,
    IReadOnlyDictionary<string, string> RouteValues);
