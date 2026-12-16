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
/// Nothing here waits: a page whose rendering does not finish at once is reported as a failure.
/// </remarks>
public sealed class OnDemandModule
{
    private readonly IOnDemandSite _site;
    private readonly PageRenderer _renderer;

    /// <summary>Creates the module side of a site.</summary>
    /// <param name="site">The on-demand pages. Its forms are served too when it also implements <see cref="IFormSite"/>.</param>
    /// <param name="renderer">Renders the pages.</param>
    public OnDemandModule(IOnDemandSite site, PageRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(renderer);
        _site = site;
        _renderer = renderer;
    }

    /// <summary>Renders the page for a request given as UTF-8 JSON with the members <c>path</c> and <c>now</c>.</summary>
    /// <returns>
    /// <see cref="OnDemandStatus.Rendered"/> with the HTML, <see cref="OnDemandStatus.NoSuchPage"/>,
    /// or <see cref="OnDemandStatus.Failed"/> with the error message.
    /// </returns>
    public OnDemandResult Render(ReadOnlySpan<byte> request)
    {
        try
        {
            using var parsed = JsonDocument.Parse(request.ToArray());
            var path = parsed.RootElement.GetProperty("path").GetString()
                ?? throw new JsonException("The request has no path.");
            var now = parsed.RootElement.GetProperty("now").GetDateTimeOffset();
            return _site.Resolve(new OnDemandRequest(path, now)) is { } page ? RenderPage(page) : NoSuchPage;
        }
        catch (Exception exception)
        {
            return Fail(exception.ToString());
        }
    }

    /// <summary>
    /// Answers a form submission given as UTF-8 JSON with the members <c>path</c>, <c>now</c>,
    /// <c>fields</c> (pairs of name and value) and <c>results</c> (the results of the host calls asked for so far, in order).
    /// </summary>
    /// <returns>
    /// <see cref="OnDemandStatus.Rendered"/> with the HTML of the answer,
    /// <see cref="OnDemandStatus.HostCallWanted"/> with the next host call as JSON, to be answered by submitting again with its result appended,
    /// <see cref="OnDemandStatus.NoSuchPage"/>, or <see cref="OnDemandStatus.Failed"/> with the error message.
    /// </returns>
    public OnDemandResult Submit(ReadOnlySpan<byte> request)
    {
        try
        {
            using var parsed = JsonDocument.Parse(request.ToArray());
            var root = parsed.RootElement;
            var path = root.GetProperty("path").GetString() ?? throw new JsonException("The submission has no path.");
            var fields = new FormFields(root.GetProperty("fields").EnumerateArray().Select(ReadField));

            var response = (_site as IFormSite)?.Submit(path, root.GetProperty("now").GetDateTimeOffset(), fields);
            foreach (var result in root.GetProperty("results").EnumerateArray())
            {
                if (response is not AwaitHostCall waiting)
                {
                    return Fail($"The form at '{path}' was given more host call results than it asked for.");
                }

                response = waiting.Then(ReadResult(result));
            }

            return response switch
            {
                null => NoSuchPage,
                ShowPage shown => RenderPage(shown.Page),
                AwaitHostCall waiting => new(OnDemandStatus.HostCallWanted, HostCallJson.Write(waiting.Call)),
                _ => Fail($"The form at '{path}' answered with an unknown kind of response."),
            };
        }
        catch (Exception exception)
        {
            return Fail(exception.ToString());
        }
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
/// <param name="Body">The HTML, the host call as JSON, or the error message, as UTF-8.</param>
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

    /// <summary>The body describes a host call. The form is submitted again with the result of that call.</summary>
    HostCallWanted = 3,
}
