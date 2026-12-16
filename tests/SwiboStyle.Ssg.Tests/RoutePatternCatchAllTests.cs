namespace SwiboStyle.Ssg.Tests;

public class RoutePatternCatchAllTests
{
    [Theory]
    [InlineData("/{*path}/", "/guide/", true, "guide")]
    [InlineData("/{*path}/", "/guide/start/", true, "guide/start")]
    [InlineData("/{*path}/", "/", false, null)]
    [InlineData("/{*path}/", "/guide/start", false, null)]
    [InlineData("/{*path}/", "/guide//start/", false, null)]
    [InlineData("/{*path}/", "/guide/../start/", false, null)]
    [InlineData("/{*path}/", "/guide/.env/", false, null)]
    [InlineData("/manual/{*path}/", "/manual/a/b/c/", true, "a/b/c")]
    [InlineData("/manual/{*path}/", "/manual/", false, null)]
    [InlineData("/manual/{*path}/", "/other/a/", false, null)]
    public void MatchesOneOrMoreRemainingSegments(string template, string path, bool expected, string? captured)
    {
        var matched = RoutePattern.Parse(template).TryMatch(path, out var values);

        Assert.Equal(expected, matched);
        Assert.Equal(captured, values.GetValueOrDefault("path"));
    }

    [Fact]
    public void MatchesParametersBeforeTheCatchAll()
    {
        Assert.True(RoutePattern.Parse("/{language}/{*path}/").TryMatch("/en/guide/start/", out var values));

        Assert.Equal("en", values["language"]);
        Assert.Equal("guide/start", values["path"]);
    }

    [Fact]
    public void TellsWhetherAPatternHasACatchAll()
    {
        Assert.True(RoutePattern.Parse("/manual/{*path}/").HasCatchAll);
        Assert.False(RoutePattern.Parse("/manual/{path}/").HasCatchAll);
    }

    [Theory]
    [InlineData("/{*path}/more/")]
    [InlineData("/{*a}/{*b}/")]
    [InlineData("/{*}/")]
    [InlineData("/{**path}/")]
    [InlineData("/x{*path}/")]
    [InlineData("/{path}/{*path}/")]
    public void RejectsMalformedCatchAllPatterns(string template)
        => Assert.Throws<ArgumentException>(() => RoutePattern.Parse(template));

    [Theory]
    [InlineData("guide", "/guide/")]
    [InlineData("guide/start", "/guide/start/")]
    public void FormatsACatchAllValueAsSegments(string value, string path)
        => Assert.Equal(path, RoutePattern.Parse("/{*path}/").Format(new RouteValues { ["Path"] = value }));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(7)]
    [InlineData("/guide")]
    [InlineData("guide/")]
    [InlineData("guide//start")]
    [InlineData("guide/../start")]
    [InlineData("guide/.env")]
    public void RejectsCatchAllValuesThatAreNotServableSegments(object? value)
        => Assert.Throws<ArgumentException>(() => RoutePattern.Parse("/{*path}/").Format(new RouteValues { ["path"] = value }));

    [Fact]
    public void HasNoWildcardFormAndIsRejectedByOnDemandRoutes()
    {
        Assert.Throws<InvalidOperationException>(() => RoutePattern.Parse("/{*path}/").ToWildcard());
        Assert.Throws<ArgumentException>(() => new OnDemandRouter().Map("/{*path}/", _ => null));
        Assert.Throws<ArgumentException>(() => new OnDemandRouter().MapPage<SamplePages.Manual.ManualPage>());
    }

    [Fact]
    public void RejectsAValueWithSeveralSegmentsForAParameterBeforeTheCatchAll()
    {
        var pattern = RoutePattern.Parse("/{language}/{*path}/");

        Assert.Equal("/en/guide/start/", pattern.Format(new RouteValues { ["language"] = "en", ["path"] = "guide/start" }));
        Assert.Throws<ArgumentException>(() => pattern.Format(new RouteValues { ["language"] = "en/guide", ["path"] = "start" }));
    }
}
