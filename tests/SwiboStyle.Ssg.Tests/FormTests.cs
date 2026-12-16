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
        .MapForm("/echo/", submission => Echo($"{submission.Fields["text"]}@{submission.Now:HH:mm}"))
        .MapForm("/rooms/{room}/", submission => submission.RouteValues["room"] == "closed"
            ? null
            : FormResponse.After(
                HostCall.PostJson(HostText.Variable("HOOK_URL"), """{"room":1}"""),
                posted => !posted.IsSuccess
                    ? Echo($"not sent: {posted.Outcome} {posted.Status}")
                    : FormResponse.After(
                        HostCall.Remember("last", submission.Fields["text"], TimeSpan.FromMinutes(5)),
                        remembered => Echo($"sent {posted.Body}, {remembered.Outcome}"))));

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
        Assert.Throws<ArgumentException>(() => new OnDemandRouter().MapForm("/a/{b}/", _ => null).MapForm("/a/{c}/", _ => null));
        Assert.Throws<ArgumentException>(() => new OnDemandRouter().MapForm("/a/{*rest}", _ => null));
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
    public async Task AsksForHostCallsOneAtATimeAndContinuesWithTheirResults()
    {
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(Router, renderer);
        string[][] fields = [["text", "note"]];
        object posted = new { outcome = "completed", status = 201, body = "ok" };

        var first = module.Submit(Submission("/rooms/a/", fields));
        var second = module.Submit(Submission("/rooms/a/", fields, posted));
        var third = module.Submit(Submission("/rooms/a/", fields, posted, new { outcome = "failed" }));

        Assert.Equal(OnDemandStatus.HostCallWanted, first.Status);
        using var call = JsonDocument.Parse(first.Body);
        Assert.Equal("postJson", call.RootElement.GetProperty("call").GetString());
        Assert.Equal("HOOK_URL", call.RootElement.GetProperty("url").GetProperty("variable").GetString());
        Assert.Equal("""{"room":1}""", call.RootElement.GetProperty("json").GetString());
        Assert.Equal(OnDemandStatus.HostCallWanted, second.Status);
        Assert.Equal("""{"call":"remember","key":"last","note":"note","seconds":300}""", Encoding.UTF8.GetString(second.Body));
        Assert.Equal(OnDemandStatus.Rendered, third.Status);
        Assert.EndsWith("<p>sent ok, Failed</p>", Encoding.UTF8.GetString(third.Body));
    }

    [Theory]
    [InlineData("unconfigured", 0, "not sent: Unconfigured 0")]
    [InlineData("failed", 0, "not sent: Failed 0")]
    [InlineData("completed", 500, "not sent: Completed 500")]
    public async Task LetsTheHandlerDecideWhenACallDidNotSucceed(string outcome, int status, string expected)
    {
        await using var renderer = new PageRenderer();

        var answer = new OnDemandModule(Router, renderer).Submit(Submission("/rooms/a/", [], new { outcome, status }));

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
        Assert.Equal(OnDemandStatus.Failed, module.Submit(Submission("/echo/", [], new { outcome = "completed" })).Status);
        Assert.Equal(OnDemandStatus.Failed, module.Submit(Submission("/rooms/a/", [], new { outcome = "unheard-of" })).Status);
        Assert.Equal(OnDemandStatus.Failed, module.Submit("{}"u8).Status);
        Assert.Equal(OnDemandStatus.Failed, module.Submit("not json"u8).Status);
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
        var verify = HostCall.PostForm("https://verify.example/", [new("secret", HostText.Variable("SECRET")), new("token", "t"), new("ip", HostText.ClientAddress)]);
        var router = new OnDemandRouter()
            .MapForm("/verify/", _ => FormResponse.After(verify, _ => Echo("")))
            .MapForm("/recall/", _ => FormResponse.After(HostCall.Recall("k"), _ => Echo("")));
        await using var renderer = new PageRenderer();
        var module = new OnDemandModule(router, renderer);

        Assert.Equal(
            """{"call":"postForm","url":{"literal":"https://verify.example/"},"fields":[{"name":"secret","value":{"variable":"SECRET"}},{"name":"token","value":{"literal":"t"}},{"name":"ip","value":{"clientAddress":true}}]}""",
            Encoding.UTF8.GetString(module.Submit(Submission("/verify/", [])).Body));
        Assert.Equal("""{"call":"recall","key":"k"}""", Encoding.UTF8.GetString(module.Submit(Submission("/recall/", [])).Body));
        Assert.Throws<ArgumentOutOfRangeException>(() => HostCall.Remember("k", "n", TimeSpan.Zero));
    }

    private static byte[] Submission(string path, string[][] fields, params object[] results)
        => JsonSerializer.SerializeToUtf8Bytes(new { path, now = Now, fields, results });

    private static FormResponse Echo(string text)
        => FormResponse.Show(EchoPage(text));

    private static Page EchoPage(string text) => Page.Create<EchoPage>("/echo/", new Dictionary<string, object?> { ["Text"] = text });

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
