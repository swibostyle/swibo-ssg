using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using SwiboStyle.Ssg.Forms;

namespace SwiboStyle.Ssg.Tests;

public class FormTests
{
    private const string Now = "2026-01-02T03:04:05Z";

    private static readonly OnDemandRouter Router = new OnDemandRouter()
        .Map("/echo/", _ => EchoPage("page"))
        .MapPost("/echo/", (FormFields form, EndpointContext context) => Echo($"{form["text"]}@{context.Now:HH:mm}"))
        .MapPost("/rooms/{room}/", async (string room, FormFields form, HostCalls host) =>
        {
            if (room == "closed")
            {
                return Results.NotFound();
            }

            var posted = await host.PostJsonAsync(HostText.Variable("HOOK_URL"), """{"room":1}""");
            if (!posted.IsSuccess)
            {
                return Echo($"not sent: {posted.Outcome} {posted.Status}");
            }

            var remembered = await host.RememberAsync("last", form["text"], TimeSpan.FromMinutes(5));
            return Echo($"sent {posted.Body}, {remembered}");
        });

    [Fact]
    public void LooksUpFieldsByNameWithoutFailingOnMissingOrRepeatedOnes()
    {
        var fields = new FormFields([new("a", "1"), new("a", "2"), new("empty", "")]);

        Assert.Equal("1", fields["a"]);
        Assert.Equal("", fields["missing"]);
        Assert.Equal("", fields["A"]);
        Assert.True(fields.Has("empty"));
        Assert.False(fields.Has("missing"));
    }

    [Fact]
    public void KeepsFormsApartFromPagesAndRejectsTwoFormsThatAnswerTheSamePaths()
    {
        Assert.Equal(["/echo/"], Router.Routes.Select(route => route.ToWildcard()));
        Assert.Equal(["/echo/", "/rooms/*/"], Router.FormRoutes.Select(route => route.ToWildcard()));
        Assert.Equal(
            """{"onDemand":["/echo/"],"forms":["/echo/","/rooms/*/"]}""",
            Encoding.UTF8.GetString(RouteManifest.ToJson(Router.Routes, Router.FormRoutes)));
        Assert.Throws<ArgumentException>(() => new OnDemandRouter().MapPost("/a/{b}/", Results.NotFound).MapPost("/a/{c}/", Results.NotFound));
        Assert.Throws<ArgumentException>(() => new OnDemandRouter().MapPost("/a/{*rest}", Results.NotFound));
    }

    [Fact]
    public async Task AnswersASubmissionWithAPageFromItsFieldsAndTime()
    {
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(Router, renderer);

        var answer = module.Submit(Submission("/echo/", [["text", "<hello>"]]));

        Assert.Equal(OnDemandStatus.Rendered, answer.Status);
        Assert.Equal("<!DOCTYPE html>\n<p>&lt;hello&gt;@03:04</p>", Encoding.UTF8.GetString(answer.Body));
    }

    [Fact]
    public async Task SuspendsTheHandlerAtEachHostCallAndContinuesItWithTheResult()
    {
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(Router, renderer);

        var first = module.Submit(Submission("/rooms/a/", [["text", "note"]], id: 7));
        var second = module.Resume(Result(7, new { outcome = "completed", status = 201, body = "ok" }));
        var third = module.Resume(Result(7, new { outcome = "failed" }));

        Assert.Equal(OnDemandStatus.HostCallWanted, first.Status);
        using var call = JsonDocument.Parse(first.Body);
        Assert.Equal("postJson", call.RootElement.GetProperty("call").GetString());
        Assert.Equal("HOOK_URL", call.RootElement.GetProperty("url").GetProperty("variable").GetString());
        Assert.Equal("""{"room":1}""", call.RootElement.GetProperty("json").GetString());
        Assert.Equal(OnDemandStatus.HostCallWanted, second.Status);
        Assert.Equal("""{"call":"remember","key":"last","note":"note","seconds":300}""", Encoding.UTF8.GetString(second.Body));
        Assert.Equal(OnDemandStatus.Rendered, third.Status);
        Assert.EndsWith("<p>sent ok, False</p>", Encoding.UTF8.GetString(third.Body));
        Assert.Equal(OnDemandStatus.Failed, module.Resume(Result(7, new { outcome = "completed" })).Status);
    }

    [Fact]
    public async Task RunsAHandlerOnceThroughLoopsAndCleanup()
    {
        var log = new List<string>();
        var router = new OnDemandRouter().MapPost("/notes/", async (HostCalls host) =>
        {
            log.Add("start");
            try
            {
                var notes = "";
                foreach (var key in new[] { "a", "b" })
                {
                    notes += await host.RecallAsync(key);
                }

                return Results.Text(notes);
            }
            finally
            {
                log.Add("cleanup");
            }
        });
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(router, renderer);

        module.Submit(Submission("/notes/", [], id: 1));
        module.Resume(Result(1, new { outcome = "completed", body = "x" }));
        var answer = module.Resume(Result(1, new { outcome = "completed", body = "y" }));

        Assert.Equal("""{"status":200,"contentType":"text/plain; charset=utf-8","body":"xy"}""", Encoding.UTF8.GetString(answer.Body));
        Assert.Equal(["start", "cleanup"], log);
    }

    [Fact]
    public async Task KeepsSubmissionsThatWaitAtTheSameTimeApart()
    {
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(Router, renderer);

        module.Submit(Submission("/rooms/a/", [["text", "one"]], id: 1));
        module.Submit(Submission("/rooms/a/", [["text", "two"]], id: 2));
        var two = module.Resume(Result(2, new { outcome = "completed", status = 200, body = "" }));
        var one = module.Resume(Result(1, new { outcome = "completed", status = 200, body = "" }));

        Assert.Contains("\"note\":\"two\"", Encoding.UTF8.GetString(two.Body), StringComparison.Ordinal);
        Assert.Contains("\"note\":\"one\"", Encoding.UTF8.GetString(one.Body), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PerformsCallsAwaitedTogetherOneAfterTheOther()
    {
        var router = new OnDemandRouter().MapPost("/both/", async (HostCalls host) =>
        {
            var notes = await Task.WhenAll(host.RecallAsync("a"), host.RecallAsync("b"));
            return Results.Text(string.Concat(notes));
        });
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(router, renderer);

        var first = module.Submit(Submission("/both/", [], id: 1));
        var second = module.Resume(Result(1, new { outcome = "completed", body = "x" }));
        var answer = module.Resume(Result(1, new { outcome = "completed", body = "y" }));

        Assert.Equal("""{"call":"recall","key":"a"}""", Encoding.UTF8.GetString(first.Body));
        Assert.Equal("""{"call":"recall","key":"b"}""", Encoding.UTF8.GetString(second.Body));
        Assert.Contains("\"body\":\"xy\"", Encoding.UTF8.GetString(answer.Body), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ForgetsSubmissionsThatTheirHostGaveUpAndReusedIds()
    {
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(Router, renderer);

        module.Submit(Submission("/rooms/a/", [], id: 1));
        module.Submit(Submission("/rooms/a/", [], id: 2, now: "2026-01-02T03:07:00Z"));
        Assert.Equal(OnDemandStatus.Failed, module.Resume(Result(1, new { outcome = "completed" })).Status);

        module.Submit(Submission("/echo/", [], id: 2, now: "2026-01-02T03:07:00Z"));
        Assert.Equal(OnDemandStatus.Failed, module.Resume(Result(2, new { outcome = "completed" })).Status);
    }

    [Fact]
    public async Task FailsASubmissionThatAwaitsSomethingElseThanAHostCallOrThrows()
    {
        var router = new OnDemandRouter()
            .MapPost("/delay/", async () =>
            {
                await new TaskCompletionSource().Task;
                return Results.NotFound();
            })
            .MapPost("/throw/", IResult () => throw new InvalidOperationException("broken handler"))
            .MapPost("/throw-later/", async (HostCalls host) =>
            {
                await host.RecallAsync("k");
                throw new InvalidOperationException("broken later");
#pragma warning disable CS0162 // Gives the lambda its return type.
                return Results.NotFound();
#pragma warning restore CS0162
            });
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(router, renderer);

        var delayed = module.Submit(Submission("/delay/", []));
        var thrown = module.Submit(Submission("/throw/", []));
        module.Submit(Submission("/throw-later/", [], id: 3));
        var thrownLater = module.Resume(Result(3, new { outcome = "completed" }));

        Assert.Equal(OnDemandStatus.Failed, delayed.Status);
        Assert.Contains("not a host call", Encoding.UTF8.GetString(delayed.Body), StringComparison.Ordinal);
        Assert.Equal(OnDemandStatus.Failed, thrown.Status);
        Assert.Contains("broken handler", Encoding.UTF8.GetString(thrown.Body), StringComparison.Ordinal);
        Assert.Equal(OnDemandStatus.Failed, thrownLater.Status);
        Assert.Contains("broken later", Encoding.UTF8.GetString(thrownLater.Body), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("unconfigured", 0, "not sent: Unconfigured 0")]
    [InlineData("failed", 0, "not sent: Failed 0")]
    [InlineData("completed", 500, "not sent: Completed 500")]
    public async Task LetsTheHandlerDecideWhenACallDidNotSucceed(string outcome, int status, string expected)
    {
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(Router, renderer);

        module.Submit(Submission("/rooms/a/", [], id: 1));
        var answer = module.Resume(Result(1, new { outcome, status }));

        Assert.EndsWith($"<p>{expected}</p>", Encoding.UTF8.GetString(answer.Body));
    }

    [Fact]
    public async Task ReportsMissingFormsAndBrokenSubmissionsWithoutThrowing()
    {
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(Router, renderer);
        var pagesOnly = new OnDemandModule(new PagesOnly(), renderer);

        Assert.Equal(OnDemandStatus.NoSuchPage, module.Submit(Submission("/elsewhere/", [])).Status);
        Assert.Equal(OnDemandStatus.NoSuchPage, module.Submit(Submission("/rooms/closed/", [])).Status);
        Assert.Equal(OnDemandStatus.NoSuchPage, pagesOnly.Submit(Submission("/echo/", [])).Status);
        module.Submit(Submission("/rooms/a/", [], id: 1));
        Assert.Equal(OnDemandStatus.Failed, module.Resume(Result(1, new { outcome = "unheard-of" })).Status);
        Assert.Equal(OnDemandStatus.Failed, module.Resume("{}"u8).Status);
        Assert.Equal(OnDemandStatus.Failed, module.Submit("{}"u8).Status);
        Assert.Equal(OnDemandStatus.Failed, module.Submit("not json"u8).Status);
    }

    [Fact]
    public async Task BindsRouteValuesByNameAndRefusesValuesOfAnotherType()
    {
        var router = new OnDemandRouter()
            .MapPost("/items/{id}/{Key}/{flag}/{big}/{name}/", (bool flag, Guid key, int id, long big, string name)
                => Results.Text($"{id} {key} {flag} {big} {name}"));
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(router, renderer);

        var bound = module.Submit(Submission("/items/12/7d444840-9dc0-11d1-b245-5ffdce74fad2/true/9999999999/x y/", []));
        var refused = module.Submit(Submission("/items/twelve/7d444840-9dc0-11d1-b245-5ffdce74fad2/true/1/x/", []));

        Assert.Contains("12 7d444840-9dc0-11d1-b245-5ffdce74fad2 True 9999999999 x y", Encoding.UTF8.GetString(bound.Body), StringComparison.Ordinal);
        Assert.Equal("""{"status":400}""", Encoding.UTF8.GetString(refused.Body));
    }

    [Fact]
    public void RefusesHandlersItCannotBindWhenTheyAreMapped()
    {
        var unknownName = Assert.Throws<ArgumentException>(() => new OnDemandRouter().MapPost("/items/{id}/", (int page) => Results.NotFound()));
        var unknownType = Assert.Throws<ArgumentException>(() => new OnDemandRouter().MapPost("/items/{id}/", (DateTime id) => Results.NotFound()));
        var complex = Assert.Throws<ArgumentException>(() => new OnDemandRouter().MapPost("/items/", (EchoPage body) => Results.NotFound()));
        var notAResult = Assert.Throws<ArgumentException>(() => new OnDemandRouter().MapPost("/items/", () => "text"));
        var taskOfOther = Assert.Throws<ArgumentException>(() => new OnDemandRouter().MapPost("/items/", () => Task.FromResult("text")));

        Assert.Contains("'page'", unknownName.Message, StringComparison.Ordinal);
        Assert.Contains("System.DateTime", unknownType.Message, StringComparison.Ordinal);
        Assert.Contains("'body'", complex.Message, StringComparison.Ordinal);
        Assert.Contains("returns System.String", notAResult.Message, StringComparison.Ordinal);
        Assert.Contains("Task", taskOfOther.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MapsAHandlerThatTakesOnlyTheContextWithoutReadingItsParameters()
    {
        var router = new OnDemandRouter()
            .MapPost("/plain/{id}/", async context =>
            {
                var note = await context.Host.RecallAsync(context.RouteValues["id"]);
                return Results.Redirect($"/done/{note}/");
            });
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(router, renderer);

        module.Submit(Submission("/plain/k/", [], id: 1));
        var answer = module.Resume(Result(1, new { outcome = "completed", body = "n" }));

        Assert.Equal(OnDemandStatus.Responded, answer.Status);
        Assert.Equal("""{"status":302,"location":"/done/n/"}""", Encoding.UTF8.GetString(answer.Body));
    }

    [Fact]
    public void CreatesResultsLikeMinimalApisDo()
    {
        Assert.Equal(new ResponseResult(302, null, "/a/", null), Results.Redirect("/a/"));
        Assert.Equal(new ResponseResult(301, null, "/a/", null), Results.Redirect("/a/", permanent: true));
        Assert.Equal(new ResponseResult(307, null, "/a/", null), Results.Redirect("/a/", preserveMethod: true));
        Assert.Equal(new ResponseResult(308, null, "/a/", null), Results.Redirect("/a/", permanent: true, preserveMethod: true));
        Assert.Equal(new ResponseResult(422, "text/csv", null, "a,b"), Results.Text("a,b", "text/csv", 422));
        Assert.Equal(new ResponseResult(204, null, null, null), Results.StatusCode(204));
        Assert.Equal(
            new ResponseResult(200, "application/json; charset=utf-8", null, """{"Name":"Aoi","Previous":null}"""),
            Results.Json(new SwiboStyle.Ssg.Docs.Pages.FormGreeting("Aoi", null), TestJson.Default.FormGreeting));
        Assert.Throws<ArgumentOutOfRangeException>(() => Results.StatusCode(99));
        Assert.Throws<ArgumentOutOfRangeException>(() => Results.Text("", statusCode: 600));
    }

    [Fact]
    public async Task LetsATestStandInForTheHost()
    {
        var site = (IFormSite)Router;

        var answer = await site.Submit("/rooms/a/", DateTimeOffset.UnixEpoch, RequestBody.FromForm(new FormFields([new("text", "t")])), new AnsweringHost())!.Value;

        Assert.Equal("sent ok, True", Assert.IsType<PageResult>(answer).Page.Parameters["Text"]);
    }

    [Fact]
    public async Task RendersPagesFromRequestsLikeTheRouterDoes()
    {
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(Router, renderer);

        var page = module.Render(Encoding.UTF8.GetBytes($$"""{"path":"/echo/","now":"{{Now}}"}"""));

        Assert.Equal("<!DOCTYPE html>\n<p>page</p>", Encoding.UTF8.GetString(page.Body));
        Assert.Equal(OnDemandStatus.NoSuchPage, module.Render(Encoding.UTF8.GetBytes($$"""{"path":"/rooms/a/","now":"{{Now}}"}""")).Status);
        Assert.Equal(OnDemandStatus.Failed, module.Render("{}"u8).Status);
    }

    [Fact]
    public async Task WritesEveryKindOfHostCallAndText()
    {
        KeyValuePair<string, HostText>[] fields = [new("secret", HostText.Variable("SECRET")), new("token", "t"), new("ip", HostText.ClientAddress)];
        var router = new OnDemandRouter()
            .MapPost("/verify/", async (HostCalls host) => Results.StatusCode((await host.PostFormAsync("https://verify.example/", fields)).Status))
            .MapPost("/recall/", async (HostCalls host) => Results.Text(await host.RecallAsync("k") ?? ""));
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(router, renderer);

        Assert.Equal(
            """{"call":"postForm","url":{"literal":"https://verify.example/"},"fields":[{"name":"secret","value":{"variable":"SECRET"}},{"name":"token","value":{"literal":"t"}},{"name":"ip","value":{"clientAddress":true}}]}""",
            Encoding.UTF8.GetString(module.Submit(Submission("/verify/", [])).Body));
        Assert.Equal("""{"call":"recall","key":"k"}""", Encoding.UTF8.GetString(module.Submit(Submission("/recall/", [])).Body));
        Assert.Throws<ArgumentOutOfRangeException>(() => HostCall.Remember("k", "n", TimeSpan.Zero));
    }

    private static byte[] Submission(string path, string[][] fields, long id = 0, string now = Now)
        => JsonSerializer.SerializeToUtf8Bytes(new { id, path, now, fields });

    private static byte[] Result(long id, object result)
        => JsonSerializer.SerializeToUtf8Bytes(new { id, result });

    private static IResult Echo(string text)
        => Results.Page(EchoPage(text));

    private static Page EchoPage(string text) => Page.Create<EchoPage>("/echo/", new Dictionary<string, object?> { ["Text"] = text });

    private sealed class AnsweringHost : HostCalls
    {
        public override Task<HostCallResult> CallAsync(HostCall call)
            => Task.FromResult(new HostCallResult(HostCallOutcome.Completed, 200, "ok"));
    }

    private sealed class PagesOnly : IOnDemandSite
    {
        public IReadOnlyList<RoutePattern> Routes => [];

        public Page? Resolve(OnDemandRequest request) => null;
    }
}

public sealed class EchoPage : ComponentBase
{
    [Parameter]
    public string Text { get; set; } = "";

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "p");
        builder.AddContent(1, Text);
        builder.CloseElement();
    }
}

[System.Text.Json.Serialization.JsonSerializable(typeof(SwiboStyle.Ssg.Docs.Pages.FormGreeting))]
internal sealed partial class TestJson : System.Text.Json.Serialization.JsonSerializerContext;
