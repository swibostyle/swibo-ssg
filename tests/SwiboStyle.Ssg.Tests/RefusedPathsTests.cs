using SwiboStyle.Ssg.Markdown;

namespace SwiboStyle.Ssg.Tests;

public sealed class RefusedPathsTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("swibo-ssg-tests-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Theory]
    [InlineData("/.env")]
    [InlineData("/.var")]
    [InlineData("/prod.env")]
    [InlineData("/.git/config")]
    [InlineData("/docs/.hidden/page/")]
    [InlineData("/appsettings.json")]
    [InlineData("/appsettings.Production.json")]
    [InlineData("/APPSETTINGS.Development.JSON")]
    [InlineData("/AGENTS.md")]
    [InlineData("/agents.md")]
    [InlineData("/sub/CLAUDE.md")]
    public void RefusesNamesThatAreNeverServed(string path) => Assert.True(RefusedPaths.IsRefused(path));

    [Theory]
    [InlineData("/")]
    [InlineData("/news/hello/")]
    [InlineData("/.well-known/security.txt")]
    [InlineData("/settings.json")]
    [InlineData("/environment/")]
    [InlineData("/agents/")]
    [InlineData("/site.css")]
    public void ServesOrdinaryNames(string path) => Assert.False(RefusedPaths.IsRefused(path));

    [Theory]
    [InlineData("/.env/")]
    [InlineData("/AGENTS.md")]
    [InlineData("/config/appsettings.Production.json")]
    public void SitePathsCannotNameThem(string path) => Assert.Throws<ArgumentException>(() => SitePath.Parse(path));

    [Fact]
    public void RoutesNeitherDeclareNorMatchThem()
    {
        Assert.Throws<ArgumentException>(() => RoutePattern.Parse("/.git/{file}/"));
        Assert.False(RoutePattern.Parse("/{name}/").TryMatch("/.env/", out _));
        Assert.False(RoutePattern.Parse("/{name}/").TryMatch("/AGENTS.md/", out _));
        Assert.True(RoutePattern.Parse("/{name}/").TryMatch("/about/", out _));
    }

    [Fact]
    public void CopyingAndLoadingLeaveThemOut()
    {
        var source = Path.Combine(_directory, "source");
        var output = Path.Combine(_directory, "output");
        Directory.CreateDirectory(Path.Combine(source, ".secret"));
        File.WriteAllText(Path.Combine(source, "README.md"), "# Home");
        File.WriteAllText(Path.Combine(source, "AGENTS.md"), "# Rules");
        File.WriteAllText(Path.Combine(source, ".env"), "KEY=value");
        File.WriteAllText(Path.Combine(source, "appsettings.Production.json"), "{}");
        File.WriteAllText(Path.Combine(source, ".secret", "figure.svg"), "<svg/>");
        File.WriteAllText(Path.Combine(source, "figure.svg"), "<svg/>");

        var copied = StaticSiteGenerator.CopyFiles(source, output, file => !MarkdownTree.IsMarkdownFile(file));
        var documents = MarkdownTree.Load(source);

        Assert.Equal(["figure.svg"], copied);
        Assert.Equal(["README.md"], documents.Select(document => document.SourceFile));
    }
}
