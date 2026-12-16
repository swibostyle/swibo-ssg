namespace SwiboStyle.Ssg.Tests;

public class PageFromRouteTests
{
    [Fact]
    public void ServesARouteInItsDirectoryForm()
        => Assert.Equal("/about/", Page.FromRoute<RoutedAbout>().Path.Value);

    [Fact]
    public void KeepsARouteWithAFileExtensionAsAFile()
        => Assert.Equal("/feed.xml", Page.FromRoute<RoutedFile>().Path.Value);

    [Fact]
    public void KeepsAFileBelowRouteParametersAsAFile()
        => Assert.Equal("/en/feed.xml", Page.FromRoute<RoutedLanguageFile>(new Dictionary<string, object?> { ["Language"] = "en" }).Path.Value);

    [Fact]
    public async Task FillsRouteParametersFromTheComponentParameters()
    {
        var page = Page.FromRoute<RoutedNote>(new Dictionary<string, object?> { ["Slug"] = "hello" });
        await using var renderer = new PageRenderer();

        Assert.Equal("/notes/hello/", page.Path.Value);
        Assert.EndsWith("hello", await renderer.RenderAsync(page));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(7)]
    [InlineData("..")]
    [InlineData(".env")]
    [InlineData("a/b")]
    public void RejectsRouteParameterValuesThatAreNotOneServableSegment(object? slug)
        => Assert.Throws<ArgumentException>(() => Page.FromRoute<RoutedNote>(new Dictionary<string, object?> { ["Slug"] = slug }));

    [Fact]
    public void RejectsComponentsWithoutExactlyOnePageDirective()
    {
        Assert.Throws<ArgumentException>(() => Page.FromRoute<Greeting>());
        Assert.Throws<ArgumentException>(() => Page.FromRoute<RoutedArticle>());
    }
}
