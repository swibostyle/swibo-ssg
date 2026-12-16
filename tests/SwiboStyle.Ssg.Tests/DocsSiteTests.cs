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
    public async Task RendersOnDemandPageFromRequestAloneAndIdenticallyEachTime()
    {
        var page = Page.Create<OnDemand>(
            OnDemand.PagePath,
            new Dictionary<string, object?> { ["RenderedAt"] = new DateTimeOffset(2026, 1, 2, 18, 4, 5, TimeSpan.Zero) });
        await using var renderer = new PageRenderer(services => services.AddSingleton(Data));

        var first = await renderer.RenderAsync(page);
        var second = await renderer.RenderAsync(page);

        Assert.Equal(first, second);
        Assert.Contains("<time datetime=\"2026-01-02T18:04:05Z\">2026年1月3日 3時04分05秒（日本時間）</time>", first);
        Assert.Contains($"<a href=\"{OnDemand.PagePath}\" aria-current=\"page\">", first);
    }
}
