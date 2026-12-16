namespace SwiboStyle.Ssg.Docs.Pages;

/// <summary>
/// The answer of the form page to an accepted submission.
/// </summary>
/// <param name="Name">The submitted name.</param>
/// <param name="Previous">When the form was last submitted at this location, if the host still remembers.</param>
public sealed record FormGreeting(string Name, DateTimeOffset? Previous);
