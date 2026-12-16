namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// The parts of a site that wait for their host while they work: pages that are rendered from what the host looks up, and tasks.
/// </summary>
/// <remarks>
/// A site that implements this next to <see cref="IOnDemandSite"/> is asked through <see cref="Get"/> for every on-demand page;
/// <see cref="IOnDemandSite.Resolve"/> is then only used where nothing can be waited for.
/// </remarks>
public interface IEndpointSite
{
    /// <summary>Starts answering a request for a page, or returns <see langword="null"/> when the site has no page at its path.</summary>
    /// <param name="path">The requested site path.</param>
    /// <param name="now">The time of the request.</param>
    /// <param name="host">What the handler can ask the host to do, and wait for.</param>
    ValueTask<IResult>? Get(string path, DateTimeOffset now, HostCalls host);

    /// <summary>Starts a task that the site asked its host to run, or returns <see langword="null"/> when the site has no task at the path.</summary>
    /// <param name="path">The path of the task.</param>
    /// <param name="now">The time the task is started.</param>
    /// <param name="host">What the task can ask the host to do, and wait for.</param>
    ValueTask<IResult>? RunTask(string path, DateTimeOffset now, HostCalls host);
}
