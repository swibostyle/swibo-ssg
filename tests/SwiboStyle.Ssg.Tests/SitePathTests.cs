namespace SwiboStyle.Ssg.Tests;

public class SitePathTests
{
    [Theory]
    [InlineData("/", "index.html")]
    [InlineData("/design/", "design/index.html")]
    [InlineData("/design/rendering/", "design/rendering/index.html")]
    [InlineData("/404.html", "404.html")]
    public void MapsToFile(string path, string expectedFile)
        => Assert.Equal(expectedFile, SitePath.Parse(path).ToRelativeFile());

    [Theory]
    [InlineData("")]
    [InlineData("design/")]
    [InlineData("/../secret")]
    [InlineData("/a/../b/")]
    [InlineData("/a//b/")]
    [InlineData("/a/./b/")]
    [InlineData("/a\\b")]
    [InlineData("/a?b")]
    [InlineData("/a#b")]
    [InlineData("/C:/outside/page.html")]
    [InlineData("/a\0b")]
    public void RejectsPathsThatCouldEscapeOrAreNotPaths(string path)
        => Assert.Throws<ArgumentException>(() => SitePath.Parse(path));
}
