using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SwiboStyle.Ssg.Docs;
using SwiboStyle.Ssg.Docs.Pages;
using SwiboStyle.Ssg.Markdown;

namespace SwiboStyle.Ssg.Tests;

public class DocsSiteTests
{
    private static readonly SiteData Data = SiteData.From([MarkdownTree.Convert("README.md", "# Home")]);

    [Fact]
    public void LinksToThePagesWithoutDocumentAtTheirDeclaredRoutes()
    {
        var routes = new OnDemandRouter().MapPage<OnDemand>().MapPage<Form>().Routes;

        Assert.Equal([OnDemand.PagePath, Form.PagePath], routes.Select(route => route.ToWildcard()));
        Assert.Contains(Data.Navigation, entry => entry.Path == OnDemand.PagePath);
        Assert.Contains(Data.Navigation, entry => entry.Path == Form.PagePath);
    }

    [Fact]
    public async Task RendersOnDemandPageFromRequestAndHostAloneAndIdenticallyEachTime()
    {
        await using var renderer = new PageRenderer(services => services.AddSingleton(Data));
        var router = new OnDemandRouter()
            .MapPage<OnDemand>(context => new Dictionary<string, object?> { ["RenderedAt"] = context.Request.Now });
        var module = new OnDemandModule(router, renderer);

        var first = Render(module, 1);
        var second = Render(module, 2);

        Assert.Equal(first, second);
        Assert.Contains("<time datetime=\"2026-01-02T18:04:05Z\">2026年1月3日 3時04分05秒（日本時間）</time>", first);
        Assert.Contains("<time datetime=\"2026-01-02T18:00:00Z\">2026年1月3日 3時00分00秒（日本時間）</time> に送信されました。", first);
        Assert.Contains($"<a href=\"{OnDemand.PagePath}\" aria-current=\"page\">", first);
    }

    private static string Render(OnDemandModule module, long id)
    {
        var asked = module.Render(JsonSerializer.SerializeToUtf8Bytes(new { id, path = OnDemand.PagePath, now = "2026-01-02T18:04:05Z" }));
        Assert.Equal($$"""{"call":"recall","key":"{{FormHandler.LastSubmissionKey}}"}""", Encoding.UTF8.GetString(asked.Body));

        var page = module.Resume(JsonSerializer.SerializeToUtf8Bytes(new { id, result = new { outcome = "completed", body = "2026-01-02T18:00:00.0000000+00:00" } }));
        Assert.Equal(OnDemandStatus.Rendered, page.Status);
        return Encoding.UTF8.GetString(page.Body);
    }
}
