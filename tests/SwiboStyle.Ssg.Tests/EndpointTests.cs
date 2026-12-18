using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SwiboStyle.Ssg.Cloudflare;
using SwiboStyle.Ssg.Forms;

namespace SwiboStyle.Ssg.Tests;

public class EndpointTests
{
    private const string Now = "2026-07-01T00:00:00+00:00";

    private static OnDemandRouter Router => new OnDemandRouter()
        .MapGet("/books/{isbn}/", async (string isbn, HostCalls host) =>
        {
            var found = await host.QueryAsync("LIBRARY", "SELECT title, pages FROM books WHERE isbn = ?", isbn);
            if (!found.IsSuccess)
            {
                return Results.Text("database unavailable", statusCode: 503);
            }

            return found.Rows is [var book] ? Results.Page(TitlePage($"{book.GetString("title")} ({book.GetInt64("pages")})")) : Results.NotFound();
        })
        .MapGet("/about/", () => Results.Page(TitlePage("about")))
        .MapPost("/api/notes/", async (JsonBody body, HostCalls host) =>
        {
            if (!await host.MatchesAsync(HostText.BearerToken, HostText.Variable("API_KEY")))
            {
                return Results.StatusCode(401);
            }

            return body.Read(EndpointJson.Default.EndpointNote) is { } note ? Results.Text($"noted {note.Text}") : Results.StatusCode(400);
        })
        .MapPost("/contact/", (FormFields form) => Results.Text($"form {form["text"]}"))
        .MapTask("/tasks/refresh/{isbn}/", async (string isbn, HostCalls host) =>
        {
            var fetched = await host.GetAsync("https://books.example/", [new("isbn", isbn)], "application/json");
            await host.PutObjectAsync("COVERS", $"{isbn}.txt", Encoding.UTF8.GetBytes(fetched.Body ?? ""), "text/plain");
        });

    [Fact]
    public async Task RendersAPageAfterItsDatabaseQueryIsAnswered()
    {
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(Router, renderer);

        var wanted = module.Render(Request(7, "/books/9784000000000/"));

        Assert.Equal(OnDemandStatus.HostCallWanted, wanted.Status);
        Assert.Equal(
            """{"call":"database","database":"LIBRARY","statements":[{"sql":"SELECT title, pages FROM books WHERE isbn = ?","parameters":["9784000000000"]}]}""",
            Encoding.UTF8.GetString(wanted.Body));

        var page = module.Resume(Result(7, new { outcome = "completed", status = 200, body = """[[{"title":"Rails","pages":320}]]""" }));

        Assert.True(OnDemandStatus.Rendered == page.Status, Encoding.UTF8.GetString(page.Body));
        Assert.Equal("<!DOCTYPE html>\n<p>Rails (320)</p>", Encoding.UTF8.GetString(page.Body));
    }

    [Fact]
    public async Task AnswersAGetWithWhatItsHandlerDecidesFromTheDatabase()
    {
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(Router, renderer);

        module.Render(Request(1, "/books/1/"));
        var missing = module.Resume(Result(1, new { outcome = "completed", status = 200, body = "[[]]" }));
        module.Render(Request(2, "/books/2/"));
        var down = module.Resume(Result(2, new { outcome = "failed" }));
        module.Render(Request(3, "/books/3/"));
        var unbound = module.Resume(Result(3, new { outcome = "unconfigured" }));

        Assert.Equal(OnDemandStatus.NoSuchPage, missing.Status);
        Assert.Equal(OnDemandStatus.Responded, down.Status);
        Assert.Contains("\"status\":503", Encoding.UTF8.GetString(down.Body), StringComparison.Ordinal);
        Assert.Equal(OnDemandStatus.Responded, unbound.Status);
        Assert.Equal(OnDemandStatus.NoSuchPage, module.Render(Request(4, "/nowhere/")).Status);
    }

    [Fact]
    public async Task RendersAGetThatAsksItsHostNothingAtOnce()
    {
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(Router, renderer);

        Assert.Equal("<!DOCTYPE html>\n<p>about</p>", Encoding.UTF8.GetString(module.Render(Request(1, "/about/")).Body));
        Assert.Equal("about", Router.Resolve(new OnDemandRequest("/about/", DateTimeOffset.UnixEpoch))!.Parameters["Text"]);
    }

    [Fact]
    public void RefusesToResolveAPageThatWaitsForItsHostWithoutOne()
        => Assert.Throws<InvalidOperationException>(() => Router.Resolve(new OnDemandRequest("/books/1/", DateTimeOffset.UnixEpoch)));

    [Fact]
    public async Task HandsAJsonBodyToItsHandlerOnceTheHostMatchedTheToken()
    {
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(Router, renderer);

        var wanted = module.Submit(JsonSubmission(5, "/api/notes/", """{"text":"hello"}"""));

        Assert.Equal(
            """{"call":"match","text":{"bearerToken":true},"expected":{"variable":"API_KEY"}}""",
            Encoding.UTF8.GetString(wanted.Body));

        var accepted = module.Resume(Result(5, new { outcome = "completed" }));
        module.Submit(JsonSubmission(6, "/api/notes/", """{"text":"hello"}"""));
        var refused = module.Resume(Result(6, new { outcome = "failed" }));
        module.Submit(JsonSubmission(8, "/api/notes/", "not json"));
        var malformed = module.Resume(Result(8, new { outcome = "completed" }));

        Assert.Contains("noted hello", Encoding.UTF8.GetString(accepted.Body), StringComparison.Ordinal);
        Assert.Contains("\"status\":401", Encoding.UTF8.GetString(refused.Body), StringComparison.Ordinal);
        Assert.Contains("\"status\":400", Encoding.UTF8.GetString(malformed.Body), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RefusesABodyOfTheOtherKind()
    {
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(Router, renderer);

        var formToJson = module.Submit(JsonSerializer.SerializeToUtf8Bytes(new { id = 1, path = "/api/notes/", now = Now, fields = new[] { new[] { "text", "t" } } }));
        var jsonToForm = module.Submit(JsonSubmission(2, "/contact/", "{}"));

        Assert.Contains("\"status\":415", Encoding.UTF8.GetString(formToJson.Body), StringComparison.Ordinal);
        Assert.Contains("\"status\":415", Encoding.UTF8.GetString(jsonToForm.Body), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunsATaskThroughItsHostCalls()
    {
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(Router, renderer);

        var fetch = module.Submit(Task(9, "/tasks/refresh/42/"));

        Assert.Equal(
            """{"call":"get","url":{"literal":"https://books.example/"},"query":[{"name":"isbn","value":{"literal":"42"}}],"accept":"application/json"}""",
            Encoding.UTF8.GetString(fetch.Body));

        var store = module.Resume(Result(9, new { outcome = "completed", status = 200, body = "hi" }));

        Assert.Equal(
            """{"call":"putObject","bucket":"COVERS","key":"42.txt","contentType":"text/plain","content":"aGk="}""",
            Encoding.UTF8.GetString(store.Body));

        var done = module.Resume(Result(9, new { outcome = "completed" }));

        Assert.Equal(OnDemandStatus.Responded, done.Status);
        Assert.Equal(OnDemandStatus.NoSuchPage, module.Submit(Task(10, "/tasks/unknown/")).Status);
        Assert.Equal(OnDemandStatus.NoSuchPage, module.Render(Request(11, "/tasks/refresh/42/")).Status);
    }

    [Fact]
    public async Task WritesTheOtherHostCalls()
    {
        var router = new OnDemandRouter()
            .MapGet("/model/", async (HostCalls host) => Results.Text((await host.RunModelAsync("AI", "@cf/some/model", """{"prompt":"p"}""")).Body ?? ""))
            .MapGet("/start/", async (HostCalls host) => Results.Text(await host.StartTaskAsync("/tasks/refresh/42/") ? "started" : "not started"))
            .MapGet("/batch/", async (HostCalls host) =>
            {
                var batch = await host.BatchAsync(
                    "LIBRARY",
                    [new("INSERT INTO t VALUES (?, ?, ?, ?, ?)", "a", 1, 2.5, true, DatabaseValue.Null), new("SELECT COUNT(*) AS n FROM t")]);
                return Results.Text(batch.IsSuccess ? $"{batch.Results.Count} {batch.Results[1].Rows[0].GetInt64("n")} {batch.Results[1].Rows[0].GetString("n")} {batch.Results[1].Rows[0].GetDouble("n")}" : "failed");
            });
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(router, renderer);

        using (var model = JsonDocument.Parse(module.Render(Request(1, "/model/")).Body))
        {
            Assert.Equal("runModel", model.RootElement.GetProperty("call").GetString());
            Assert.Equal("AI", model.RootElement.GetProperty("service").GetString());
            Assert.Equal("@cf/some/model", model.RootElement.GetProperty("model").GetString());
            Assert.Equal("""{"prompt":"p"}""", model.RootElement.GetProperty("input").GetString());
        }

        Assert.Equal("""{"call":"startTask","path":"/tasks/refresh/42/"}""", Encoding.UTF8.GetString(module.Render(Request(2, "/start/")).Body));
        Assert.Contains("not started", Encoding.UTF8.GetString(module.Resume(Result(2, new { outcome = "failed" })).Body), StringComparison.Ordinal);
        Assert.Equal(
            """{"call":"database","database":"LIBRARY","statements":[{"sql":"INSERT INTO t VALUES (?, ?, ?, ?, ?)","parameters":["a",1,2.5,1,null]},{"sql":"SELECT COUNT(*) AS n FROM t","parameters":[]}]}""",
            Encoding.UTF8.GetString(module.Render(Request(3, "/batch/")).Body));
        Assert.Contains(
            "2 3 3 3",
            Encoding.UTF8.GetString(module.Resume(Result(3, new { outcome = "completed", status = 200, body = """[[],[{"n":3}]]""" })).Body),
            StringComparison.Ordinal);
        module.Render(Request(4, "/batch/"));
        Assert.Contains(
            "failed",
            Encoding.UTF8.GetString(module.Resume(Result(4, new { outcome = "completed", status = 200, body = "not rows" })).Body),
            StringComparison.Ordinal);
    }

    [Fact]
    public void RefusesAnIntegerTheHostWouldChange()
    {
        DatabaseValue largest = 9_007_199_254_740_991;
        DatabaseValue smallest = -9_007_199_254_740_991;

        Assert.Equal("9007199254740991", largest.ToString());
        Assert.Equal("-9007199254740991", smallest.ToString());
        Assert.Throws<ArgumentOutOfRangeException>(() => { DatabaseValue value = 9_007_199_254_740_993; });
        Assert.Throws<ArgumentOutOfRangeException>(() => { DatabaseValue value = long.MinValue; });
    }

    [Fact]
    public void RejectsHandlersThatCannotBeBound()
    {
        Assert.Throws<ArgumentException>(() => new OnDemandRouter().MapGet("/a/", (FormFields form) => Results.NotFound()));
        Assert.Throws<ArgumentException>(() => new OnDemandRouter().MapGet("/a/", (JsonBody body) => Results.NotFound()));
        Assert.Throws<ArgumentException>(() => new OnDemandRouter().MapPost("/a/", (JsonBody body, FormFields form) => Results.NotFound()));
        Assert.Throws<ArgumentException>(() => new OnDemandRouter().MapTask("/a/", () => Results.NotFound()));
        Assert.Throws<ArgumentException>(() => new OnDemandRouter().MapTask("/a/", () => { }).MapTask("/a/", () => { }));
    }

    [Fact]
    public void ListsThePatternsAWorkerMustSeeBeforeTheStaticFiles()
    {
        RoutePattern[] routes =
        [
            RoutePattern.Parse("/"),
            RoutePattern.Parse("/monthly/"),
            RoutePattern.Parse("/monthly/{year}/{month}/"),
            RoutePattern.Parse("/books/{isbn}/"),
            RoutePattern.Parse("/api/admin/import/"),
        ];

        Assert.Equal(
            ["/", "/api/admin/import", "/api/admin/import/", "/books/*", "/monthly", "/monthly/*"],
            CloudflareWorkerRoutes.WorkerFirstPatterns(routes));
    }

    [Fact]
    public void StopsWhenTheWranglerFileListsOtherPatternsThanTheRoutes()
    {
        RoutePattern[] routes = [RoutePattern.Parse("/contact/"), RoutePattern.Parse("/books/{isbn}/")];

        CloudflareWorkerRoutes.Check(
            """
            {
              // written by hand
              "assets": { "run_worker_first": ["/contact/", "/books/*", "/contact"], },
            }
            """,
            "wrangler.jsonc",
            routes);
        var missing = Assert.Throws<InvalidOperationException>(
            () => CloudflareWorkerRoutes.Check("""{"assets":{"run_worker_first":["/contact/"]}}""", "wrangler.jsonc", routes));
        Assert.Contains("\"/books/*\", \"/contact\", \"/contact/\"", missing.Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => CloudflareWorkerRoutes.Check("{}", "wrangler.jsonc", routes));
    }

    [Fact]
    public void WritesTheRouteManifestBesideCheckingTheWranglerFile()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var wrangler = Path.Combine(directory.FullName, "wrangler.jsonc");
            var manifest = Path.Combine(directory.FullName, "worker", "routes.json");
            File.WriteAllText(wrangler, """{"assets":{"run_worker_first":["/books/*","/contact","/contact/"]}}""");

            CloudflareWorkerRoutes.Write(manifest, wrangler, [RoutePattern.Parse("/books/{isbn}/")], [RoutePattern.Parse("/contact/")]);

            Assert.Equal(RouteManifest.ToJson([RoutePattern.Parse("/books/{isbn}/")], [RoutePattern.Parse("/contact/")]), File.ReadAllBytes(manifest));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RendersAPageWhoseComponentAwaitsItsHost()
    {
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(new OnDemandRouter().MapPage<ShelfPage>(), renderer);

        var first = module.Render(Request(11, "/shelf/9784000000000/"));

        Assert.Equal(OnDemandStatus.HostCallWanted, first.Status);
        Assert.Contains("\"parameters\":[\"9784000000000\"]", Encoding.UTF8.GetString(first.Body), StringComparison.Ordinal);

        var second = module.Resume(Result(11, new { outcome = "completed", status = 200, body = """[[{"title":"Rails"}]]""" }));

        Assert.True(second.Status == OnDemandStatus.HostCallWanted, Encoding.UTF8.GetString(second.Body));
        Assert.Equal("""{"call":"recall","key":"shelf-note"}""", Encoding.UTF8.GetString(second.Body));

        var page = module.Resume(Result(11, new { outcome = "completed", status = 200, body = "on loan" }));

        Assert.Equal(OnDemandStatus.Rendered, page.Status);
        Assert.Equal("<!DOCTYPE html>\n<p>Rails, on loan</p>", Encoding.UTF8.GetString(page.Body));
    }

    [Fact]
    public async Task RefusesAComponentThatAwaitsSomethingElseThanItsHost()
    {
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(new OnDemandRouter().MapPage<ShelfPage>(), renderer);

        var failed = module.Render(Request(12, "/shelf/slow/"));

        Assert.Equal(OnDemandStatus.Failed, failed.Status);
        Assert.Contains("The page of '/shelf/slow/' awaits something that is not a host call.", Encoding.UTF8.GetString(failed.Body), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReleasesWhatAPageHeldWhenItFailsToStart()
    {
        var released = new ReleasedCount();
        await using var renderer = new PageRenderer(services => services.AddSingleton(released).AddScoped<ScopedProbe>());
        var module = new OnDemandModule(new OnDemandRouter().MapPage<BrokenPage>(), renderer);

        var failed = module.Render(Request(13, "/broken/"));

        Assert.Equal(OnDemandStatus.Failed, failed.Status);
        Assert.Equal(1, released.Value);
    }

    [Fact]
    public async Task RefusesToGiveAHostToAPageRenderedWithoutOne()
    {
        await using var renderer = new PageRenderer();
        var page = Page.Create<ShelfPage>("/shelf/9784000000000/", new Dictionary<string, object?> { ["Isbn"] = "9784000000000" });

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => renderer.RenderAsync(page));

        Assert.Contains("rendered without a host", failure.Message, StringComparison.Ordinal);
    }

    private static byte[] Request(long id, string path)
        => JsonSerializer.SerializeToUtf8Bytes(new { id, path, now = Now });

    private static byte[] JsonSubmission(long id, string path, string json)
        => JsonSerializer.SerializeToUtf8Bytes(new { id, path, now = Now, json });

    private static byte[] Task(long id, string path)
        => JsonSerializer.SerializeToUtf8Bytes(new { id, path, now = Now, task = true });

    private static byte[] Result(long id, object result)
        => JsonSerializer.SerializeToUtf8Bytes(new { id, result });

    private static Page TitlePage(string text) => Page.Create<EchoPage>("/echo/", new Dictionary<string, object?> { ["Text"] = text });
}

public sealed record EndpointNote(string Text);

[System.Text.Json.Serialization.JsonSourceGenerationOptions(PropertyNamingPolicy = System.Text.Json.Serialization.JsonKnownNamingPolicy.CamelCase)]
[System.Text.Json.Serialization.JsonSerializable(typeof(EndpointNote))]
internal sealed partial class EndpointJson : System.Text.Json.Serialization.JsonSerializerContext;

[Microsoft.AspNetCore.Components.Route("/shelf/{isbn}/")]
public sealed class ShelfPage : Microsoft.AspNetCore.Components.ComponentBase
{
    private string _text = "";

    [Microsoft.AspNetCore.Components.Parameter]
    public string Isbn { get; set; } = "";

    [Microsoft.AspNetCore.Components.Inject]
    public HostCalls Host { get; set; } = default!;

    protected override async System.Threading.Tasks.Task OnParametersSetAsync()
    {
        if (Isbn == "slow")
        {
            await System.Threading.Tasks.Task.Delay(TimeSpan.FromMinutes(1));
        }

        var books = await Host.QueryAsync("LIBRARY", "SELECT title FROM books WHERE isbn = ?", Isbn);
        var note = await Host.RecallAsync("shelf-note");
        _text = $"{books.Rows[0].GetString("title")}, {note}";
    }

    protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "p");
        builder.AddContent(1, _text);
        builder.CloseElement();
    }
}

public sealed class ReleasedCount
{
    public int Value { get; set; }
}

public sealed class ScopedProbe(ReleasedCount released) : IDisposable
{
    public void Dispose() => released.Value++;
}

[Microsoft.AspNetCore.Components.Route("/broken/")]
public sealed class BrokenPage : Microsoft.AspNetCore.Components.ComponentBase
{
    [Microsoft.AspNetCore.Components.Inject]
    public ScopedProbe Probe { get; set; } = default!;

    protected override void OnInitialized() => throw new InvalidOperationException("The page cannot start.");
}
