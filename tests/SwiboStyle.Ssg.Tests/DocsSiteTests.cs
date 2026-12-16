using SwiboStyle.Ssg.Docs;
using SwiboStyle.Ssg.Markdown;

namespace SwiboStyle.Ssg.Tests;

public class DocsSiteTests
{
    private static readonly SiteData Data = DocsSite.CreateData([MarkdownTree.Convert("README.md", "# Home")]);

    [Fact]
    public void SiteDataSurvivesJson()
        => Assert.Equal(Data.Navigation, SiteData.FromJson(Data.ToJson()).Navigation);

    [Fact]
    public async Task RendersOnDemandPageFromRequestAloneAndIdenticallyEachTime()
    {
        var site = new DocsSite(SiteData.FromJson(Data.ToJson()));
        var request = new OnDemandRequest(DocsSite.OnDemandDemoPath, new DateTimeOffset(2026, 1, 2, 18, 4, 5, TimeSpan.Zero));
        await using var renderer = new PageRenderer();

        var first = await renderer.RenderAsync(site.Resolve(request)!);
        var second = await renderer.RenderAsync(site.Resolve(request)!);

        Assert.Equal(first, second);
        Assert.Contains("<time datetime=\"2026-01-02T18:04:05Z\">2026年1月3日 3時04分05秒（日本時間）</time>", first);
        Assert.Contains($"<a href=\"{DocsSite.OnDemandDemoPath}\" aria-current=\"page\">", first);
    }

    [Fact]
    public void LinksToTheDemoPagesAtTheirDeclaredRoutes()
    {
        var site = new DocsSite(Data);

        Assert.Equal([DocsSite.OnDemandDemoPath, DocsSite.FormDemoPath], site.Routes.Select(route => route.ToWildcard()));
        Assert.Equal([DocsSite.FormDemoPath], site.FormRoutes.Select(route => route.ToWildcard()));
        Assert.Contains(Data.Navigation, entry => entry.Path == DocsSite.FormDemoPath);
    }

    [Fact]
    public void HasNoOnDemandPageAtOtherPaths()
        => Assert.Null(new DocsSite(Data).Resolve(new OnDemandRequest("/", DateTimeOffset.UnixEpoch)));
}
