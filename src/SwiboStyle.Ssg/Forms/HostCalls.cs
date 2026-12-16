namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// What an endpoint asks its host to do: the only things a handler can <see langword="await"/>.
/// </summary>
/// <remarks>
/// <para>
/// The rendering module cannot reach the network or keep anything by itself. Each call here is described as data and handed to the host,
/// which performs it while the handler is suspended, and the handler continues with the result.
/// Awaiting anything else, such as a timer or <see cref="Task.Run(Action)"/>, never completes there; the submission is reported as a failure.
/// </para>
/// <para>
/// A test can pass its own subclass to a handler to stand in for the host.
/// </para>
/// </remarks>
public abstract class HostCalls
{
    /// <summary>Asks the host to perform a call. The task completes with what came of it; it does not fail when the call does.</summary>
    public abstract Task<HostCallResult> CallAsync(HostCall call);

    /// <summary>Sends an HTTP <c>POST</c> request with form fields as its body.</summary>
    public Task<HostCallResult> PostFormAsync(HostText url, IEnumerable<KeyValuePair<string, HostText>> fields)
        => CallAsync(HostCall.PostForm(url, fields));

    /// <summary>Sends an HTTP <c>POST</c> request with JSON text as its body.</summary>
    public Task<HostCallResult> PostJsonAsync(HostText url, string json)
        => CallAsync(HostCall.PostJson(url, json));

    /// <summary>Reads a note left by <see cref="RememberAsync"/>, or <see langword="null"/> when there is none.</summary>
    public async Task<string?> RecallAsync(string key)
        => (await CallAsync(HostCall.Recall(key)).ConfigureAwait(false)).Body;

    /// <summary>
    /// Leaves a note that <see cref="RecallAsync"/> finds until it expires, and tells whether the host kept it.
    /// The host keeps notes on a best-effort basis: a note can be lost early, and is not shared between all locations of the host.
    /// </summary>
    public async Task<bool> RememberAsync(string key, string note, TimeSpan lifetime)
        => (await CallAsync(HostCall.Remember(key, note, lifetime)).ConfigureAwait(false)).Outcome == HostCallOutcome.Completed;
}
