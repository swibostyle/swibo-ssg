namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// One request that is being answered: the handler's unfinished work, and the host calls it is waiting for.
/// </summary>
internal sealed class EndpointRun(string path, DateTimeOffset started) : HostCalls
{
    private readonly Queue<(HostCall Call, TaskCompletionSource<HostCallResult> Result)> _waiting = new();

    public string Path { get; } = path;

    public DateTimeOffset Started { get; } = started;

    /// <summary>The handler's answer in the making, once the handler waits for a host call.</summary>
    public Task<IResult>? Answer { get; set; }

    /// <summary>The page being rendered, once one of its components waits for a host call.</summary>
    public PageRendering? Rendering { get; set; }

    /// <summary>The call the host is to perform next, or <see langword="null"/> when the handler is not waiting for one.</summary>
    public HostCall? Next => _waiting.TryPeek(out var waiting) ? waiting.Call : null;

    public override Task<HostCallResult> CallAsync(HostCall call)
    {
        ArgumentNullException.ThrowIfNull(call);

        // The handler continues inside SetResult, on the caller's stack: there is no other thread to continue on.
        var result = new TaskCompletionSource<HostCallResult>();
        _waiting.Enqueue((call, result));
        return result.Task;
    }

    /// <summary>Hands the handler the result of <see cref="Next"/>, and lets it run until it finishes or waits again.</summary>
    public void Complete(HostCallResult result) => _waiting.Dequeue().Result.SetResult(result);
}
