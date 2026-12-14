using System.Text;

namespace SwiboSsg.Tests;

public class OnDemandRouterTests
{
    [Theory]
    [InlineData("/news/{slug}/", "/news/hello/", true, "hello")]
    [InlineData("/news/{slug}/", "/news/hello", false, null)]
    [InlineData("/news/{slug}/", "/news/", false, null)]
    [InlineData("/news/{slug}/", "/news//", false, null)]
    [InlineData("/news/{slug}/", "/news/a/b/", false, null)]
    [InlineData("/news/{slug}/", "/News/hello/", false, null)]
    [InlineData("/news/{slug}/", "/other/hello/", false, null)]
    public void MatchesOneSegmentPerParameter(string template, string path, bool expected, string? slug)
    {
        var matched = RoutePattern.Parse(template).TryMatch(path, out var values);

        Assert.Equal(expected, matched);
        Assert.Equal(slug, values.GetValueOrDefault("slug"));
    }

    [Theory]
    [InlineData("/on-demand/", "/on-demand/")]
    [InlineData("/news/{slug}/", "/news/*/")]
    [InlineData("/{year}/{slug}/", "/*/*/")]
    public void ConvertsToWildcardForm(string template, string wildcard)
        => Assert.Equal(wildcard, RoutePattern.Parse(template).ToWildcard());

    [Theory]
    [InlineData("/news/{slug}")]
    [InlineData("news/{slug}/")]
    [InlineData("/news/{}/")]
    [InlineData("/news/{a}-{b}/")]
    [InlineData("/news/x{slug}/")]
    [InlineData("/news/*/")]
    [InlineData("/{id}/{id}/")]
    [InlineData("/../{id}/")]
    [InlineData("/a//b/")]
    public void RejectsMalformedPatterns(string template)
        => Assert.Throws<ArgumentException>(() => RoutePattern.Parse(template));

    [Fact]
    public void ResolvesThroughTheFirstMatchingRouteWithItsValues()
    {
        var router = new OnDemandRouter()
            .Map("/on-demand/", _ => Page.Create<Greeting>("/on-demand/"))
            .Map("/news/{slug}/", context => context.RouteValues["slug"] == "missing"
                ? null
                : Page.Create<Greeting>(context.Request.Path, new Dictionary<string, object?> { ["Name"] = context.RouteValues["slug"] }));

        Assert.Equal("/on-demand/", router.Resolve(Request("/on-demand/"))?.Path.Value);
        Assert.Equal("hello", router.Resolve(Request("/news/hello/"))?.Parameters["Name"]);
        Assert.Null(router.Resolve(Request("/news/missing/")));
        Assert.Null(router.Resolve(Request("/elsewhere/")));
    }

    [Fact]
    public void RejectsTwoRoutesThatAnswerTheSamePaths()
        => Assert.Throws<ArgumentException>(() => new OnDemandRouter()
            .Map("/news/{slug}/", _ => null)
            .Map("/news/{id}/", _ => null));

    [Fact]
    public void WritesRoutesForHostsInWildcardFormAndStableOrder()
    {
        var router = new OnDemandRouter().Map("/news/{slug}/", _ => null).Map("/about/", _ => null);

        Assert.Equal("""{"onDemand":["/about/","/news/*/"]}""", Encoding.UTF8.GetString(RouteManifest.ToJson(router.Routes)));
    }

    private static OnDemandRequest Request(string path) => new(path, DateTimeOffset.UnixEpoch);
}
