namespace SwiboStyle.Ssg.Docs;

/// <summary>
/// The answer of the form demo to an accepted submission.
/// </summary>
/// <param name="Name">The submitted name.</param>
/// <param name="Previous">When the form was last submitted at this location, if the host still remembers.</param>
public sealed record FormDemoGreeting(string Name, DateTimeOffset? Previous);
