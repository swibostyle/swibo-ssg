namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// What came of a <see cref="HostCall"/>.
/// </summary>
/// <param name="Outcome">Whether the host performed the call.</param>
/// <param name="Status">The HTTP status of the response, or <c>0</c> when the call was not an HTTP request or got no response.</param>
/// <param name="Body">The text of the response or the recalled note, or <see langword="null"/> when there is none.</param>
public sealed record HostCallResult(HostCallOutcome Outcome, int Status, string? Body)
{
    /// <summary>Whether an HTTP request was answered with a status from 200 to 299.</summary>
    public bool IsSuccess => Outcome == HostCallOutcome.Completed && Status is >= 200 and <= 299;
}

/// <summary>Whether the host performed a <see cref="HostCall"/>.</summary>
public enum HostCallOutcome
{
    /// <summary>The host performed the call. For an HTTP request, a response arrived, with whatever status.</summary>
    Completed,

    /// <summary>The call names a variable that is not configured on the host, so nothing was sent.</summary>
    Unconfigured,

    /// <summary>The host tried and failed: the request got no response in time, or the note could not be kept.</summary>
    Failed,
}
