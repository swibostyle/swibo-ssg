using System.Text;
using System.Text.Json;
using SwiboStyle.Ssg.Forms;

namespace SwiboStyle.Ssg;

/// <summary>
/// Answers the requests of an on-demand host: bytes in, a status and bytes out.
/// </summary>
/// <remarks>
/// This is the managed side of the boundary between a rendering module and its host.
/// The module of a site exports functions that pass their input here and hand the result back.
/// Nothing here waits: a page whose rendering does not finish at once is reported as a failure,
/// and a handler that awaits a host call is kept until the host hands in the result with <see cref="Resume"/>.
/// It is not safe to call from several threads at once.
/// </remarks>
public sealed class OnDemandModule
{
    // Longer than a host takes for all the calls of one submission. A submission still waiting after this was given up by its host.
    private static readonly TimeSpan RunLifetime = TimeSpan.FromMinutes(2);

    private readonly Dictionary<long, EndpointRun> _runs = [];
    private readonly IOnDemandSite _site;
    private readonly PageRenderer _renderer;

    /// <summary>Creates the module side of a site.</summary>
    /// <param name="site">
    /// The on-demand pages. Its forms are served too when it also implements <see cref="IFormSite"/>,
    /// and its pages and tasks can wait for the host when it also implements <see cref="IEndpointSite"/>.
    /// </param>
    /// <param name="renderer">Renders the pages.</param>
    public OnDemandModule(IOnDemandSite site, PageRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(renderer);
        _site = site;
        _renderer = renderer;
    }

    /// <summary>
    /// Renders the page for a request given as UTF-8 JSON with the members <c>path</c> and <c>now</c>,
    /// and <c>id</c> (a number the host chooses for this request) when the host can perform host calls for it.
    /// </summary>
    /// <returns>
    /// <see cref="OnDemandStatus.Rendered"/> with the HTML, <see cref="OnDemandStatus.NoSuchPage"/>,
    /// <see cref="OnDemandStatus.Responded"/> with an answer that is not a page, as JSON,
    /// <see cref="OnDemandStatus.HostCallWanted"/> with the host call the handler awaits as JSON, to be answered with <see cref="Resume"/>,
    /// or <see cref="OnDemandStatus.Failed"/> with the error message.
    /// </returns>
    public OnDemandResult Render(ReadOnlySpan<byte> request)
    {
        try
        {
            using var parsed = JsonDocument.Parse(request.ToArray());
            var root = parsed.RootElement;
            var id = root.TryGetProperty("id", out var idValue) ? idValue.GetInt64() : 0;
            var path = root.GetProperty("path").GetString() ?? throw new JsonException("The request has no path.");
            var now = root.GetProperty("now").GetDateTimeOffset();
            if (_site is not IEndpointSite endpoints)
            {
                return _site.Resolve(new OnDemandRequest(path, now)) is { } page ? RenderPage(page) : NoSuchPage;
            }

            return Start(id, path, now, run => endpoints.Get(path, now, run));
        }
        catch (Exception exception)
        {
            return Fail(exception.ToString());
        }
    }

    /// <summary>
    /// Starts answering a submission given as UTF-8 JSON with the members <c>id</c> (a number the host chooses for this submission),
    /// <c>path</c>, <c>now</c>, and either <c>fields</c> (pairs of name and value) or <c>json</c> (the JSON body as text).
    /// With the member <c>task</c> set, it starts the task at the path instead, which the site asked its host to run.
    /// </summary>
    /// <returns>
    /// <see cref="OnDemandStatus.Rendered"/> with the HTML of the answer,
    /// <see cref="OnDemandStatus.Responded"/> with an answer that is not a page, as JSON,
    /// <see cref="OnDemandStatus.HostCallWanted"/> with the host call the handler awaits as JSON, to be answered with <see cref="Resume"/>,
    /// <see cref="OnDemandStatus.NoSuchPage"/>, or <see cref="OnDemandStatus.Failed"/> with the error message.
    /// </returns>
    public OnDemandResult Submit(ReadOnlySpan<byte> request)
    {
        try
        {
            using var parsed = JsonDocument.Parse(request.ToArray());
            var root = parsed.RootElement;
            var id = root.TryGetProperty("id", out var idValue) ? idValue.GetInt64() : 0;
            var path = root.GetProperty("path").GetString() ?? throw new JsonException("The submission has no path.");
            var now = root.GetProperty("now").GetDateTimeOffset();
            if (root.TryGetProperty("task", out var task) && task.ValueKind == JsonValueKind.True)
            {
                return _site is IEndpointSite endpoints ? Start(id, path, now, run => endpoints.RunTask(path, now, run)) : NoSuchPage;
            }

            var body = root.TryGetProperty("json", out var json)
                ? RequestBody.FromJson(json.GetString() ?? throw new JsonException("The JSON body of the submission is not text."))
                : RequestBody.FromForm(new FormFields(root.GetProperty("fields").EnumerateArray().Select(ReadField)));
            return _site is IFormSite forms ? Start(id, path, now, run => forms.Submit(path, now, body, run)) : NoSuchPage;
        }
        catch (Exception exception)
        {
            return Fail(exception.ToString());
        }
    }

    /// <summary>
    /// Continues a request whose handler awaits a host call, given as UTF-8 JSON with the members <c>id</c> (as passed to <see cref="Render"/> or <see cref="Submit"/>)
    /// and <c>result</c> (what came of the call: <c>outcome</c>, and <c>status</c> and <c>body</c> when there are any).
    /// </summary>
    /// <returns>The same kinds of answer as <see cref="Submit"/>.</returns>
    public OnDemandResult Resume(ReadOnlySpan<byte> request)
    {
        try
        {
            using var parsed = JsonDocument.Parse(request.ToArray());
            var id = parsed.RootElement.GetProperty("id").GetInt64();
            var result = ReadResult(parsed.RootElement.GetProperty("result"));
            if (!_runs.Remove(id, out var run))
            {
                return Fail($"No request with the id {id} is waiting for a host call.");
            }

            Complete(run, result);
            return run.Rendering is { } rendering ? ContinueRendering(id, run, rendering) : Continue(id, run, run.Answer!);
        }
        catch (Exception exception)
        {
            return Fail(exception.ToString());
        }
    }

    private OnDemandResult Start(long id, string path, DateTimeOffset now, Func<EndpointRun, ValueTask<IResult>?> handler)
    {
        foreach (var given in _runs.Where(run => run.Key == id || run.Value.Started + RunLifetime < now).Select(run => run.Key).ToList())
        {
            _runs.Remove(given, out var givenUp);
            givenUp!.Rendering?.Abandon();
        }

        var run = new EndpointRun(path, now);
        return WithoutSynchronizationContext(() => handler(run)) is { } answer ? Continue(id, run, answer.AsTask()) : NoSuchPage;
    }

    private OnDemandResult Continue(long id, EndpointRun run, Task<IResult> answer)
    {
        if (answer.IsCompleted)
        {
            return answer.GetAwaiter().GetResult() switch
            {
                PageResult shown => ContinueRendering(id, run, _renderer.Begin(shown.Page, run)),
                NotFoundResult => NoSuchPage,
                ResponseResult response => new(OnDemandStatus.Responded, ResultJson.Write(response)),
                null => Fail($"The handler of '{run.Path}' answered with no result."),
                var other => Fail($"The handler of '{run.Path}' answered with a {other.GetType()}, which was not created with Results."),
            };
        }

        run.Answer = answer;
        return Wait(id, run, "handler");
    }

    private OnDemandResult ContinueRendering(long id, EndpointRun run, PageRendering rendering)
    {
        if (rendering.IsCompleted)
        {
            return new(OnDemandStatus.Rendered, Encoding.UTF8.GetBytes(rendering.Finish()));
        }

        run.Rendering = rendering;
        var waiting = Wait(id, run, "page");
        if (waiting.Status == OnDemandStatus.Failed)
        {
            rendering.Abandon();
        }

        return waiting;
    }

    private OnDemandResult Wait(long id, EndpointRun run, string waiting)
    {
        if (run.Next is not { } call)
        {
            return Fail(
                $"The {waiting} of '{run.Path}' awaits something that is not a host call. " +
                "Nothing else ever completes in the rendering module: no timer, no other thread, no network.");
        }

        _runs[id] = run;
        return new(OnDemandStatus.HostCallWanted, HostCallJson.Write(call));
    }

    /// <summary>
    /// Runs handler code so that whatever it awaits continues right where the awaited task is completed,
    /// instead of being posted to the caller's synchronization context to run later.
    /// </summary>
    private static T WithoutSynchronizationContext<T>(Func<T> action)
    {
        var caller = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            return action();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(caller);
        }
    }

    /// <summary>
    /// Hands a run the result of the host call it waits for, and lets it continue before this returns.
    /// A handler continues in place; a component continues where its renderer's synchronization context is current.
    /// </summary>
    private static void Complete(EndpointRun run, HostCallResult result)
    {
        if (run.Rendering is { } rendering)
        {
            rendering.InRenderer(() => run.Complete(result));
            return;
        }

        WithoutSynchronizationContext(() =>
        {
            run.Complete(result);
            return true;
        });
    }

    private static OnDemandResult NoSuchPage => new(OnDemandStatus.NoSuchPage, []);

    private static OnDemandResult Fail(string message) => new(OnDemandStatus.Failed, Encoding.UTF8.GetBytes(message));

    private OnDemandResult RenderPage(Page page)
    {
        var render = _renderer.RenderAsync(page);
        return render.IsCompleted
            ? new(OnDemandStatus.Rendered, Encoding.UTF8.GetBytes(render.GetAwaiter().GetResult()))
            : Fail($"Rendering '{page.Path}' did not complete synchronously.");
    }

    private static KeyValuePair<string, string> ReadField(JsonElement field)
        => field.GetArrayLength() == 2 && field[0].GetString() is { } name && field[1].GetString() is { } value
            ? new(name, value)
            : throw new JsonException("A form field is not a pair of name and value.");

    private static HostCallResult ReadResult(JsonElement result)
    {
        var outcome = result.GetProperty("outcome").GetString() switch
        {
            "completed" => HostCallOutcome.Completed,
            "unconfigured" => HostCallOutcome.Unconfigured,
            "failed" => HostCallOutcome.Failed,
            var other => throw new JsonException($"Unknown host call outcome '{other}'."),
        };
        var status = result.TryGetProperty("status", out var statusValue) ? statusValue.GetInt32() : 0;
        var body = result.TryGetProperty("body", out var bodyValue) ? bodyValue.GetString() : null;
        return new(outcome, status, body);
    }
}

/// <summary>What an <see cref="OnDemandModule"/> reports for one request.</summary>
/// <param name="Status">The kind of answer.</param>
/// <param name="Body">The HTML, the host call or the answer as JSON, or the error message, as UTF-8.</param>
public readonly record struct OnDemandResult(OnDemandStatus Status, byte[] Body);

/// <summary>The kind of answer of an <see cref="OnDemandModule"/>. The numbers are what the module's exports return to the host.</summary>
public enum OnDemandStatus
{
    /// <summary>The body is the HTML of the page.</summary>
    Rendered = 0,

    /// <summary>The site has no page or form at the path.</summary>
    NoSuchPage = 1,

    /// <summary>The body is an error message.</summary>
    Failed = 2,

    /// <summary>The body describes a host call. The request continues when the host hands in the result of that call.</summary>
    HostCallWanted = 3,

    /// <summary>The body describes an answer that is not a page, as JSON: a status, and a content type, location and body when there are any.</summary>
    Responded = 4,
}
